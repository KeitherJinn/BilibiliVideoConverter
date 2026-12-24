using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class MainWindow
{
    private HistoryStore? History => _prefs.RecordHistory ? new(_prefs.HistoryPath) : null;
    private int _filter;
    private ExportSettings? _reviewSettings;
    private bool _syncFilter;

    private void SystemAppearanceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_prefs.Brightness == 2 && !Dispatcher.HasShutdownStarted)
            Dispatcher.InvokeAsync(() =>
            {
                Appearance.ApplyTheme(_prefs.BlueTheme, _prefs.Brightness);
                foreach (var row in _rows) row.RefreshText();
            });
    }

    private void CompactChanged(object sender, RoutedEventArgs e)
    {
        _prefs.Compact = CompactBox.IsChecked == true;
        foreach (var row in _rows) row.SetCompact(_prefs.Compact);
        SaveSettings();
    }

    private void ExcludeChanged(object sender, RoutedEventArgs e)
    {
        _prefs.ExcludeOutput = ExcludeBox.IsChecked == true;
        SaveSettings();
        StatusLine("目录规则已保存，按 F5 重新扫描。", "Folder rule saved. Press F5 to rescan.");
    }

    private void InsertField(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string field }) return;
        string text = "{" + field + "}";
        int start = TemplateBox.SelectionStart;
        if (TemplateBox.Text.Length - TemplateBox.SelectionLength + text.Length > TemplateBox.MaxLength) return;
        TemplateBox.SelectedText = text;
        TemplateBox.CaretIndex = start + text.Length;
        TemplateBox.Focus();
    }

    private void TestEncoder(object sender, RoutedEventArgs e) => _ = TestEncoderAsync();
    private async Task TestEncoderAsync()
    {
        var mode = (VideoEncoder)EncoderBox.SelectedIndex;
        TestEncoderButton.IsEnabled = false;
        GpuState.Text = Pick("正在测试编码器…", "Testing encoder…");
        try
        {
            bool enabled = await VideoEncoding.AvailableAsync(_engine, mode);
            if ((int)mode == EncoderBox.SelectedIndex)
                GpuState.Text = enabled ? VideoEncoding.Id(mode) + Pick(" · 可用", " · Available") : VideoEncoding.Unavailable(mode);
        }
        catch (Exception ex) { GpuState.Text = ex.Message; }
        finally { TestEncoderButton.IsEnabled = true; }
    }

    private void ShowHistory(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        var window = new HistoryWindow(_prefs, _engine) { Owner = this };
        window.ShowDialog();
        SaveSettings();
        _ = RefreshMatchesAsync();
    }

    private bool Included(QueueRow row) => _filter switch
    {
        0 => true,
        5 => row.MissingVideo,
        6 => row.MissingAudio,
        7 => row.Suspect,
        8 => row.Category == QueueKind.Pending && !row.HasMatches,
        _ => (int)row.Category == _filter
    };

    private void CounterChanged(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncFilter || Busy || sender is not RadioButton { Tag: string code }) return;
        FilterBox.SelectedIndex = int.Parse(code);
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || Busy || FilterBox.SelectedIndex < 0) return;
        _filter = FilterBox.SelectedIndex;
        _syncFilter = true;
        foreach (var counter in Counters.Children.OfType<RadioButton>())
            counter.IsChecked = (string)counter.Tag == _filter.ToString();
        _syncFilter = false;
        UpdateList();
    }

    private void UpdateView()
    {
        if (!Busy)
        {
            ExportSettings spec;
            try { spec = GetSettings(); } catch (ArgumentException) { spec = new(_output, Kind); }
            // Rechecking hashes or toggling smart fill does not change the requested media.
            var target = spec with { VerifyHashes = false, FillMissing = false };
            bool invalidate = _reviewSettings != target;
            _reviewSettings = target;
            foreach (var row in _rows)
            {
                if (invalidate && (row.Review != null || row.ReviewError != null)) row.SetReview(null);
                row.Classify(spec);
            }
            var view = CollectionViewSource.GetDefaultView(_rows);
            if (_filter != 0) view.Filter = item => Included((QueueRow)item);
            else if (view.Filter != null) view.Filter = null;
        }

        string[] labels = ["All", "Pending", "Existing", "Partial", "Failure"];
        var counts = new int[5];
        counts[0] = _rows.Count;
        foreach (var row in _rows) counts[(int)row.Category]++;
        for (int i = 0; i < counts.Length; i++)
            ((RadioButton)Counters.Children[i]).Content = $"{FindResource("Ui." + labels[i])}  {counts[i]}";
        QueueScroll.Visibility = Vis(_rows.Count == 0);
        FilterEmpty.Visibility = Vis(_rows.Count > 0 && !_rows.Any(Included));
        DeepButton.IsEnabled = !Busy && _rows.Count > 0;
    }

    private async void DeepCheck(object sender, RoutedEventArgs e) => await CheckQueueAsync();

    internal async Task CheckQueueAsync()
    {
        if (Busy || _rows.Count == 0) return;
        ExportSettings spec;
        try { spec = GetSettings(); } catch (ArgumentException ex) { Alert(ex.Message); return; }
        var ct = Begin(false);
        ExportText.Text = Pick("取消查重", "Cancel check");
        System.Windows.Automation.AutomationProperties.SetName(ExportButton, ExportText.Text);
        var session = new ExportSession(_engine, spec, History);
        var details = new List<string>();
        int complete = 0, partial = 0, fresh = 0, failed = 0, files = 0;
        try
        {
            Bar.IsIndeterminate = false;
            for (int i = 0; i < _rows.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var row = _rows[i];
                Bar.Value = 100d * i / _rows.Count;
                StatusLine($"深度查重 {i + 1}/{_rows.Count}  ·  {row.Name}",
                    $"Checking {i + 1}/{_rows.Count}  ·  {row.Name}");
                var choice = row.Choice;
                int current = i;
                try
                {
                    var progress = new Progress<ExportProgress>(p =>
                    {
                        if (!Busy || ct.IsCancellationRequested || i != current) return;
                        Bar.Value = (current + p.Fraction) * 100d / _rows.Count;
                        StatusLine($"深度查重 {current + 1}/{_rows.Count}  ·  {p.Stage}  ·  {row.Name}",
                            $"Checking {current + 1}/{_rows.Count}  ·  {p.Stage}  ·  {row.Name}");
                    });
                    var result = await Task.Run(() => session.InspectAsync(choice, ct, progress), ct);
                    row.SetReview(result);
                    files += result.Confirmed.Count;
                    if (result.Complete) complete++;
                    else if (result.Partial) partial++;
                    else fresh++;
                    details.Add(row.Name + "\n" + row.MatchTip);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    row.SetReview(null, ex.Message);
                    failed++;
                    details.Add(row.Name + "\n" + ex.Message);
                }
            }
            if (session.Warning != null) details.Insert(0, session.Warning);
            string zh = $"已核验 {files} 个成品 · 齐全 {complete} · 部分 {partial} · 待导出 {fresh}";
            string en = $"Verified {files} files · Complete {complete} · Partial {partial} · Pending {fresh}";
            if (failed != 0) { zh += $" · 未检查 {failed}"; en += $" · Unchecked {failed}"; }
            if (session.Warning != null) { zh += " · 历史库异常"; en += " · History unavailable"; }
            StatusLine(zh, en, string.Join("\n\n", details), failed > 0 || session.Warning != null ? "\uE7BA" : "\uE73E");
        }
        catch (OperationCanceledException) { StatusLine("已停止查重，未写入媒体文件。", "Check stopped. No media written."); }
        finally { Finish(); }
    }
}
