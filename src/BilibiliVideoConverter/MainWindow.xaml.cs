using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Win32;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class MainWindow : Window
{
    private readonly Preferences _prefs;
    private readonly ObservableCollection<QueueRow> _rows = [];
    private readonly Engine _engine = new(Path.Combine(AppContext.BaseDirectory, "engine"));
    private CancellationTokenSource? _running;
    private bool _ready, _closing, _bulk, _exporting;
    private string _detail = "";
    private (string Zh, string En) _summary = ("本地处理，文件不会上传", "Files stay on this device");
    private int _lastVideo;
    private string _output = Scanner.DefaultOutput;
    private static Visibility Vis(bool show) => show ? Visibility.Visible : Visibility.Collapsed;
    private OutputKind Kind => Both.IsChecked == true ? OutputKind.Both : VideoOnly.IsChecked == true ? OutputKind.Video : OutputKind.Audio;
    private bool Busy => _running != null;

    public MainWindow() : this(Preferences.Load()) { }

    internal MainWindow(Preferences preferences)
    {
        _prefs = preferences;
        Appearance.ApplyTheme(_prefs.BlueTheme, _prefs.Brightness);
        Appearance.ApplyLanguage(_prefs.English);
        InitializeComponent();
        BrightnessBox.SelectedIndex = Math.Clamp(_prefs.Brightness, 0, 2);
        CompactBox.IsChecked = _prefs.Compact;
        ExcludeBox.IsChecked = _prefs.ExcludeOutput;
        LanguageBox.SelectedIndex = _prefs.English ? 1 : 0;
        ShowSource();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 18);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 18);
        StateChanged += (_, _) =>
        {
            bool max = WindowState == WindowState.Maximized;
            Shell.Margin = max ? new Thickness(7) : new Thickness(0);
            MaxGlyph.Text = max ? "\uE923" : "\uE922";
        };
        QueueList.ItemsSource = _rows;
        AudioRate.ItemsSource = ExportSettings.StandardRates.Select(x => $"{x} kbps").ToArray();
        RefreshOptionLabels();
        Apply(_prefs.Export);
        UpdateList();
    }

    private void AppearanceChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_ready || Busy) return;
        if (sender == ThemeBox || sender == BrightnessBox)
        {
            _prefs.BlueTheme = ThemeBox.SelectedIndex == 1;
            _prefs.Brightness = BrightnessBox.SelectedIndex;
            Appearance.ApplyTheme(_prefs.BlueTheme, _prefs.Brightness);
            foreach (var row in _rows) row.RefreshText();
        }
        else
        {
            _prefs.English = LanguageBox.SelectedIndex == 1;
            Appearance.ApplyLanguage(_prefs.English);
            RefreshOptionLabels();
            foreach (var row in _rows) row.RefreshText();
            RefreshSettings();
            UpdateList();
            Status.Text = Pick(_summary.Zh, _summary.En);
            Status.ToolTip = Status.Text;
        }
        SaveSettings();
    }

    private sealed record ThemeOption(string Name, string Color);

    private void RefreshOptionLabels()
    {
        bool ready = _ready;
        _ready = false;
        ThemeBox.ItemsSource = new[]
        {
            new ThemeOption((string)FindResource("Ui.Pink"), "#F46691"),
            new ThemeOption((string)FindResource("Ui.Blue"), "#00A1D6")
        };
        ThemeBox.SelectedIndex = _prefs.BlueTheme ? 1 : 0;
        // The popup lives outside the window's visual tree.
        FileMenuItem.Header = FindResource("Ui.AddFiles");
        FolderMenuItem.Header = FindResource("Ui.AddFolder");
        SourceMenuItem.Header = FindResource("Ui.ChangeSource");
        int index = AudioQuality.SelectedIndex;
        AudioQuality.ItemsSource = Enumerable.Range(0, 10)
            .Select(x => x == 0 ? Pick("V0  ·  最高", "V0  ·  Best") : "V" + x).ToArray();
        AudioQuality.SelectedIndex = Math.Max(0, index);
        _ready = ready;
    }

    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        SystemEvents.UserPreferenceChanged += SystemAppearanceChanged;
        Closed += (_, _) => SystemEvents.UserPreferenceChanged -= SystemAppearanceChanged;
        var paths = Environment.GetCommandLineArgs().Skip(1).Where(p => File.Exists(p) || Directory.Exists(p)).ToArray();
        if (paths.Length > 0) await Scan(paths);
        else if (Directory.Exists(_prefs.Cache)) await Scan([_prefs.Cache], true);
        else StatusLine("请添加素材，或选择 B 站源目录", "Add media or choose your Bilibili source folder");
    }

    private void UpdateList()
    {
        if (_bulk) return;
        UpdateView();
        int total = _rows.Count(Included);
        var chosen = _rows.Where(x => x.Selected && Included(x)).ToArray();
        Count.Text = _rows.Count.ToString();
        SelectAll.IsChecked = chosen.Length == 0 ? false : chosen.Length == total ? true : null;
        ListTools.IsEnabled = total > 0 && !Busy;
        Summary.Text = Pick($"已选 {chosen.Length} 项", $"{chosen.Length} selected") + $"    ·    {Names.Bytes(chosen.Sum(r => r.Item.Size))}";
        EmptyInfo.Visibility = Vis(_rows.Count == 0 && !Busy);
        DropButton.Height = total == 0 ? 150 : 70;
        ExportButton.IsEnabled = Busy || chosen.Length > 0;
        if (!Busy)
        {
            int unusable = 0;
            ExportSettings opts;
            try { opts = GetSettings(); }
            catch (ArgumentException ex)
            {
                CompatibilityBox.Visibility = Visibility.Visible;
                FilePreview.Text = OutputPreview.Text = Pick("请调整导出设置", "Check export settings");
                FilePreview.ToolTip = OutputPreview.ToolTip = ex.Message;
                Compatibility.Text = ex.Message;
                ExportButton.ToolTip = ex.Message;
                ExportButton.IsEnabled = false;
                ExportText.Text = Pick("需调整导出设置", "Check export settings");
                System.Windows.Automation.AutomationProperties.SetName(ExportButton, ExportText.Text);
                return;
            }
            var previewRow = chosen.FirstOrDefault() ?? _rows.FirstOrDefault();
            string stem = previewRow == null ? TemplateBox.Text : FileNaming.Stem(previewRow.Choice, opts);
            FilePreview.ToolTip = FilePreview.Text = stem;
            OutputPreview.Text = (string)FindResource("Ui.NamingHint");
            OutputPreview.ToolTip = OutputPreview.Text;
            if (previewRow != null)
            {
                var extensions = Exporter.Extensions(previewRow.Choice, opts);
                var files = new[] { extensions.Video, extensions.Audio }.Where(e => e != null).Select(e => stem + e).ToArray();
                if (files.Length > 0)
                {
                    OutputPreview.Text = Pick("预览  ", "Preview  ") + string.Join("  ·  ", files);
                    OutputPreview.ToolTip = string.Join("\n", files) + "\n" + FindResource("Ui.NamingHint");
                }
            }
            var problems = new HashSet<string>();
            var notes = new HashSet<string>();
            foreach (var row in _rows)
            {
                var preview = Exporter.Preview(row.Choice, opts);
                row.SetPreview(preview.Formats, row.Selected && Included(row) ? preview.Problem : null);
                if (!row.Selected || !Included(row)) continue;
                if (preview.Problem is { } problem) { problems.Add(problem); unusable++; }
                else if (preview.Note.Length > 0) notes.Add(preview.Note);
            }
            bool blocked = opts.StrictLossless && unusable > 0;
            CompatibilityBox.Visibility = Vis(notes.Count + problems.Count > 0);
            Compatibility.Text = string.Join("\n", problems.Concat(notes).Take(3));
            if (unusable > 0)
            {
                string reason = blocked ? Pick($"严格无损已拦截 {unusable} 项。请调整设置或取消勾选。", $"Strict lossless blocked {unusable}. Change settings or deselect these items.")
                    : Pick($"当前格式将跳过 {unusable} 项。", $"{unusable} will be skipped.");
                Compatibility.Text = reason + "\n" + Compatibility.Text;
            }
            ExportButton.IsEnabled = !blocked && chosen.Length > unusable;
            string verb = chosen.Length > 0 && chosen.All(r => r.State == JobState.Completed)
                ? Pick("再次导出", "Export again") : Pick("开始导出", "Export");
            if (opts.FillMissing) verb = Pick("检查并补全", "Check and fill");
            if (blocked || (chosen.Length > 0 && chosen.Length == unusable)) verb = Pick("需调整导出设置", "Check export settings");
            ExportText.Text = chosen.Length <= unusable || blocked ? verb : $"{verb}  ({chosen.Length - unusable})";
            ExportButton.ToolTip = unusable > 0 ? Compatibility.Text : null;
            ExportGlyph.Text = "\uE896";
            System.Windows.Automation.AutomationProperties.SetName(ExportButton, verb);
        }
    }

    private void StatusLine(string zh, string en, string detail = "", string icon = "\uE72E")
    {
        _summary = (zh, en);
        StatusIcon.Text = icon;
        Status.Text = Pick(zh, en);
        Status.ToolTip = Status.Text;
        _detail = detail;
        MoreStatus.Visibility = Vis(detail.Length > 0);
    }

    private CancellationToken Begin(bool export)
    {
        _matchRead?.Cancel();
        FindExports.IsEnabled = ViewTools.IsEnabled = false;
        _running = new CancellationTokenSource();
        _exporting = export;
        AppearancePicker.IsEnabled = SourceLocation.IsEnabled = OutputPanel.IsEnabled = false;
        Actions.IsEnabled = ListTools.IsEnabled = QueueList.IsEnabled = SettingsPanel.IsEnabled = ResetButton.IsEnabled = DragArea.IsEnabled = false;
        EmptyInfo.Visibility = Visibility.Collapsed;
        Bar.Visibility = Visibility.Visible;
        Bar.Value = 0; Bar.IsIndeterminate = !export;
        ExportButton.IsEnabled = true; ExportGlyph.Text = "\uE71A";
        ExportText.Text = export ? Pick("取消导出", "Cancel export") : Pick("停止扫描", "Stop scan");
        System.Windows.Automation.AutomationProperties.SetName(ExportButton, ExportText.Text);
        StatusLine(export ? "正在准备导出" : "正在查找媒体文件…", export ? "Preparing export" : "Looking for media…", icon: "\uE895");
        return _running.Token;
    }

    private void Finish()
    {
        _running?.Dispose(); _running = null;
        AppearancePicker.IsEnabled = SourceLocation.IsEnabled = OutputPanel.IsEnabled = true;
        Actions.IsEnabled = QueueList.IsEnabled = SettingsPanel.IsEnabled = ResetButton.IsEnabled = DragArea.IsEnabled = true;
        Bar.IsIndeterminate = false; Bar.Visibility = Visibility.Collapsed;
        UpdateList();
        FindExports.IsEnabled = ViewTools.IsEnabled = true;
        if (_closing) Close();
        else _ = RefreshMatchesAsync();
    }

    private void BindRow(QueueRow row)
    {
        row.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(QueueRow.Selected)) UpdateList(); };
    }

    internal async Task Scan(string[] paths, bool refreshCache = false)
    {
        if (Busy) return;
        var ct = Begin(false);
        try
        {
            var progress = new Progress<string>(s => { if (Busy && !ct.IsCancellationRequested) StatusLine(s, s, icon: "\uE721"); });
            string? excluded = _prefs.ExcludeOutput ? _output : null;
            var result = await Task.Run(() => new Scanner(_engine).ScanAsync(paths, ct, progress, excluded), ct);
            ct.ThrowIfCancellationRequested();
            if (refreshCache)
            {
                // Commit the folder only after a successful scan. Manual imports survive source changes.
                if (!Directory.Exists(paths[0]))
                {
                    StatusLine("源目录不可用，请重新选择", "Source folder unavailable. Choose another folder.", paths[0], "\uE7BA");
                    return;
                }
                var fresh = result.Items.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var stale in _rows.Where(r => r.FromSource && !fresh.Contains(r.Item.Key)).ToList())
                    _rows.Remove(stale);
                if (!string.Equals(_prefs.Cache, paths[0], StringComparison.OrdinalIgnoreCase))
                {
                    _prefs.Cache = paths[0];
                    ShowSource();
                    SaveSettings();
                }
            }
            var seen = _rows.ToDictionary(r => r.Item.Key, r => r, StringComparer.OrdinalIgnoreCase);
            int added = 0;
            foreach (var item in result.Items)
            {
                seen.TryGetValue(item.Key, out var old);
                var row = new QueueRow(item, refreshCache && old?.FromSource != false);
                row.SetCompact(_prefs.Compact);
                if (old != null)
                {
                    if (!refreshCache) continue;
                    if (!row.Restore(old))
                        result.Issues.Add(new(item.Source, row.Extra));
                    BindRow(row);
                    _rows[_rows.IndexOf(old)] = row;
                }
                else { BindRow(row); _rows.Add(row); added++; }
            }
            int found = result.Items.Count;
            (string zh, string en) = found == 0 ? ("未找到可用的媒体文件", "No supported media found")
                : refreshCache ? ($"已识别 {found} 项  ·  仅在本机处理", $"Found {found}  ·  All processing is local")
                : added == 0 ? ("所选文件已在队列中", "Already in the queue")
                : ($"已添加 {added} 项  ·  仅在本机处理", $"Added {added}  ·  All processing is local");
            int issues = result.Issues.Count;
            if (issues > 0)
                StatusLine(zh + $"  ·  {issues} 项提示", en + $"  ·  Alerts: {issues}",
                    string.Join("\n\n", result.Issues.Select(i => i.Path + "\n" + i.Description)), "\uE7BA");
            else StatusLine(zh, en);
        }
        catch (OperationCanceledException) { StatusLine("已停止扫描", "Scan stopped"); }
        catch (Exception ex) { StatusLine("扫描失败，请查看详情", "Scan failed. See details.", ex.Message, "\uE7BA"); }
        finally { Finish(); }
    }

    private async void ExportClick(object sender, RoutedEventArgs e)
    {
        if (Busy)
        {
            ExportButton.IsEnabled = false;
            ExportText.Text = Pick("正在停止…", "Stopping…");
            _running!.Cancel(); return;
        }
        var pending = _rows.Where(r => r.Selected && Included(r)).ToList();
        if (pending.Count == 0) return;
        ExportSettings spec;
        try { spec = GetSettings(); }
        catch (ArgumentException ex) { Alert(ex.Message); return; }
        var rejected = pending.Where(row => Exporter.Problem(row.Choice, spec) != null).ToList();
        if (spec.StrictLossless && rejected.Count > 0) { UpdateList(); return; }
        if (rejected.Count > 0)
        {
            foreach (var row in rejected)
                row.SetState(JobState.Skipped, "#A65E13", Exporter.Problem(row.Choice, spec)!);
            pending.RemoveAll(rejected.Contains);
            if (pending.Count == 0) return;
        }
        SaveSettings();
        var token = Begin(true);
        var details = rejected.Select(row => $"{row.Name}\n{row.Status} · {row.Extra}").ToList();
        int done = 0, failed = 0, created = 0, reused = 0;
        var session = new ExportSession(_engine, spec, History);
        foreach (var r in pending) r.SetState(JobState.Waiting);
        try
        {
            string accent = FindResource("Accent").ToString()!;
            for (int index = 0; index < pending.Count; index++)
            {
                if (token.IsCancellationRequested) break;
                var row = pending[index];
                var task = row.Choice;
                var current = index;
                bool active = true;
                row.SetState(JobState.Preparing, accent);
                StatusLine($"正在导出 {index + 1} / {pending.Count}    {task.Name}",
                    $"Exporting {index + 1} / {pending.Count}    {task.Name}", icon: "\uE896");
                try
                {
                    var progress = new Progress<ExportProgress>(p =>
                    {
                        if (!active || !Busy || token.IsCancellationRequested) return;
                        Bar.Value = (current + p.Fraction) / pending.Count * 100;
                        row.SetState(JobState.Exporting, accent, $"{p.Stage}   {p.Fraction:P0}");
                    });
                    var batch = await Task.Run(() => session.RunAsync(task, token, progress), token);
                    var result = batch.Report;
                    created += batch.Created;
                    reused += result.Files.Count - batch.Created;
                    details.Add(ReportText.Format(result));
                    row.SetState(JobState.Completed, "#047D65");
                    row.SetReport(result);
                    if (result.Verified)
                        row.SetReview(new(result.Files.Select(f => new OutputProof(f, MediaFile.Open(f.Path),
                            f.Tracks.Any(t => t.Track.Source.Video), f.Tracks.Any(t => t.Track.Method == Transfer.Encode))).ToArray(), null, []));
                    done++;
                }
                catch (OperationCanceledException) { row.SetState(JobState.Canceled); break; }
                catch (Exception ex)
                {
                    failed++;
                    row.SetState(JobState.Failed, "#C3314A", ex.Message);
                    details.Add(task.Name + "\n" + ex.Message);
                    if (spec.StrictLossless) break;
                }
                finally { active = false; }
            }
        }
        finally
        {
            int remaining = pending.Count(r => r.State == JobState.Waiting);
            foreach (var r in pending.Where(r => r.State == JobState.Waiting)) r.SetState(JobState.Ready);
            string text = token.IsCancellationRequested ? $"已停止  ·  完成 {done} 项" :
                failed > 0 ? $"完成 {done} 项  ·  失败 {failed} 项" : $"导出完成  ·  已保存 {created} 个文件";
            if (rejected.Count > 0) text += $"  ·  跳过 {rejected.Count} 项";
            string en = token.IsCancellationRequested ? $"Stopped  ·  Completed {done}" :
                failed > 0 ? $"Completed {done}  ·  Failed {failed}" : $"Export complete  ·  Files saved: {created}";
            if (rejected.Count > 0) en += $"  ·  Skipped {rejected.Count}";
            if (remaining > 0) { text += $"  ·  未开始 {remaining} 项"; en += $"  ·  Not started {remaining}"; }
            if (done > 0 && spec.CheckHashes && failed == 0 && !token.IsCancellationRequested)
            {
                text += "  ·  已逐轨校验";
                en += "  ·  Tracks checked";
            }
            if (reused > 0) { text += $"  ·  复用 {reused} 个"; en += $"  ·  Reused {reused}"; }
            if (session.Warning != null)
            {
                details.Insert(0, session.Warning);
                text += "  ·  历史库异常"; en += "  ·  History unavailable";
            }
            StatusLine(text, en, string.Join("\n\n", details), failed > 0 || rejected.Count > 0 || session.Warning != null ? "\uE7BA" : "\uE73E");
            Finish();
        }
    }

    private void SelectAllClick(object sender, RoutedEventArgs e)
    {
        _bulk = true;
        foreach (var row in _rows.Where(Included)) row.Selected = SelectAll.IsChecked == true;
        _bulk = false;
        UpdateList();
    }
    private void ClearAll(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        _matchRead?.Cancel();
        _rows.Clear(); FilterBox.SelectedIndex = 0; UpdateList(); StatusLine("已清空队列，源文件与导出结果均保留", "Queue cleared. All files were kept.");
    }
    private void OpenReport(object sender, RoutedEventArgs e)
    {
        if (!Busy && sender is Button { DataContext: QueueRow { HasReport: true } row })
        {
            var dialog = new ReportWindow(row, _engine) { Owner = this };
            dialog.ShowDialog();
            if (!dialog.CheckedFiles) return;
            string details = ReportText.Format(row.Report!);
            if (row.CheckError != null) row.SetReview(null);
            UpdateList();
            _ = RefreshMatchesAsync();
            if (row.CheckError is { } reason)
                StatusLine($"复核失败  ·  {row.Name}", $"Recheck failed  ·  {row.Name}",
                    reason + "\n\n" + Pick("上次结果", "Previous results") + "\n" + details, "\uE7BA");
            else
            {
                StatusLine($"复核通过  ·  {row.Name}", $"Verified  ·  {row.Name}", details, "\uE73E");
                if (History is { } store) _ = SaveCheckAsync(store, row.Report!);
            }
        }
    }
    private async Task SaveCheckAsync(HistoryStore store, ExportResult report)
    {
        try
        {
            await Task.Run(() =>
            {
                var saved = store.Read(Path.GetDirectoryName(report.Files[0].Path));
                foreach (var file in report.Files)
                {
                    var entry = saved.FirstOrDefault(h => h.File.Path.Equals(file.Path, StringComparison.OrdinalIgnoreCase) &&
                        h.File.Tracks.Select(t => t.Track).SequenceEqual(file.Tracks.Select(t => t.Track)) &&
                        h.File.Tracks.Zip(file.Tracks).All(pair => pair.First.OutputHash == null || pair.First.OutputHash == pair.Second.OutputHash));
                    if (entry != null) store.RecordCheck(entry, file);
                }
            });
        }
        catch (Exception ex)
        {
            if (!Busy) StatusLine("复核通过，但历史记录更新失败", "Verified, but history could not be updated", ex.Message, "\uE7BA");
        }
    }

    private void Edit(object sender, RoutedEventArgs e)
    {
        if (!Busy && sender is Button { DataContext: QueueRow row })
        {
            if (new EditWindow(row, _output, TemplateBox.Text) { Owner = this }.ShowDialog() == true)
            {
                row.SetMatches([]);
                _ = RefreshMatchesAsync();
            }
            UpdateList();
        }
    }
    private void Remove(object sender, RoutedEventArgs e)
    {
        if (!Busy && sender is Button { DataContext: QueueRow row })
        {
            _rows.Remove(row); UpdateList(); StatusLine("已从队列移除 1 项", "Removed one item from the queue");
        }
    }
    private void ImportMenu(object sender, RoutedEventArgs e)
    {
        var menu = ImportButton.ContextMenu!;
        menu.PlacementTarget = ImportButton; menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
    private async void AddFiles(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        var dialog = new OpenFileDialog { Title = Pick("选择视频或音频", "Select video or audio files"), Multiselect = true, Filter = Pick("媒体文件|", "Media files|") + string.Join(';', Scanner.Extensions.Select(ext => "*" + ext)) + Pick("|所有文件|*.*", "|All files|*.*") };
        if (dialog.ShowDialog(this) == true) await Scan(dialog.FileNames);
    }
    private string? Folder(string title, string location)
    {
        var dialog = new OpenFolderDialog { Title = title, InitialDirectory = Directory.Exists(location) ? location : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) };
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }
    private async void AddFolder(object sender, RoutedEventArgs e)
    {
        if (!Busy && Folder(Pick("添加媒体文件夹", "Add a media folder"), _prefs.Cache) is { } path) await Scan([path]);
    }
    private async void ChangeCache(object sender, RoutedEventArgs e)
    {
        if (!Busy && Folder(Pick("选择 B 站源目录", "Choose Bilibili source folder"), _prefs.Cache) is { } path)
            await Scan([path], true);
    }
    private async void Rescan(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        if (!Directory.Exists(_prefs.Cache)) { ChangeCache(sender, e); return; }
        await Scan([_prefs.Cache], true);
    }
    private void ShowSource()
    {
        SourceSummary.Text = _prefs.Cache;
        SourceLocation.ToolTip = _prefs.Cache;
    }

    internal void SetFolder(string path)
    {
        bool changed = !string.Equals(_output, path, StringComparison.OrdinalIgnoreCase);
        _output = path;
        OutputLocation.ToolTip = path;
        var leaf = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
        string shortPath = string.IsNullOrEmpty(parent) ? path : Path.Combine("…", Path.GetFileName(parent), leaf);
        OutputSummary.Text = path.Length <= 32 ? path : shortPath.Length <= 34 ? shortPath : Path.Combine("…", leaf);
        if (changed)
        {
            foreach (var row in _rows) { row.SetMatches([]); row.SetReview(null); }
            if (_rows.Count > 0)
            {
                if (_ready) UpdateList();
                _ = RefreshMatchesAsync();
            }
        }
    }
    private void ChooseOutput(object sender, RoutedEventArgs e)
    {
        if (Busy || Folder(Pick("选择保存位置", "Choose output folder"), _output) is not { } path) return;
        SetFolder(path);
        SaveSettings();
    }
    private void OpenOutput(object sender, RoutedEventArgs e)
    {
        try
        {
            string dir = Directory.CreateDirectory(_output).FullName;
            Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = false, ArgumentList = { dir } });
        }
        catch (Exception ex) { Alert(ex.Message); }
    }
    private void Reset(object sender, RoutedEventArgs e) { Apply(new ExportSettings(_output)); UpdateList(); _ = RefreshMatchesAsync(); }
    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = !Busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }
    private async void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (!Busy && e.Data.GetData(DataFormats.FileDrop) is string[] files) await Scan(files);
    }
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!Busy) { _matchRead?.Cancel(); SaveSettings(); return; }
        e.Cancel = true;
        if (_exporting && MessageBox.Show(this, Pick("停止当前导出并关闭？已完成的文件会保留。", "Stop exporting and close? Completed files will be kept."), Pick("正在导出", "Exporting"), MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (!Busy) { e.Cancel = false; SaveSettings(); return; }
        _closing = true;
        _running!.Cancel();
    }
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1) { Help(sender, e); e.Handled = true; return; }
        if (Busy) return;
        if (e.Key == Key.F5) { Rescan(sender, e); e.Handled = true; }
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        if (e.Key == Key.H) { ShowHistory(sender, e); e.Handled = true; }
        if (e.Key == Key.D) { DeepCheck(sender, e); e.Handled = true; }
        if (e.Key == Key.F) { ReviewMatches(this, e); e.Handled = true; }
        if (e.Key == Key.O) { AddFiles(sender, e); e.Handled = true; }
        if (e.Key == Key.I) { AddFolder(sender, e); e.Handled = true; }
        if (e.Key == Key.Enter && ExportButton.IsEnabled) { ExportClick(sender, e); e.Handled = true; }
    }
    private void Minimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void Maximize(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    private void CloseWindow(object sender, RoutedEventArgs e) => Close();
    private void Alert(string text) => MessageBox.Show(this, text, "BilibiliVideoConverter", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Detail(object sender, RoutedEventArgs e) => ShowInfo(Pick("任务详情", "Job details"), _detail);
    private void Help(object sender, RoutedEventArgs e) => ShowInfo(Pick("使用说明", "Help"), English ? $"""
BilibiliVideoConverter   ·   1.3

1   Choose folders and appearance
Select the Bilibili source path above the queue to choose your offline video folder. The app scans it on startup and when you press F5. Changing folders refreshes automatic entries and keeps manually added media. Under Save to, select the output path or folder icon to choose a destination.

Bilibili source
{_prefs.Cache}

Save to
{_output}

Use the top bar to choose Blossom pink or Sky blue and English or Simplified Chinese. Your choices are saved. The controls are available when no scan or export is running.

2   Add and review media
Drop files or folders into the queue, or use Ctrl+O for files and Ctrl+I for a folder. Use the pencil to edit a title or pick tracks. Titles come from cache metadata, embedded titles or file names. Video includes the selected soundtrack. Audio exports a separate audio file. Both produces one of each.

Press Ctrl+F to search file names in the current output folder. Queue hints show same, numbered or similar names for videos and separate audio. Click a hint to inspect files and optionally deselect that item. Refresh checks for added or removed files. Name matches do not verify content.

3   Pick a format and quality
MP4 copies compatible tracks and converts others to H.264 or AAC. Expand MP4 settings for CRF or bitrate controls. MKV always copies the selected tracks.
Original audio chooses a compatible extension. M4A copies AAC or ALAC. Choose FLAC or ALAC (.m4a) for lossless compression, or WAV for uncompressed PCM. Conversion cannot restore audio detail that the source has lost.
MP3 includes the full soundtrack, including speech. Choose a standard CBR rate, V0–V9 for VBR, or any whole number from 8 to 320 kbps for ABR. Some rates require resampling. Surround sound is mixed down to stereo. MP3 is lossy.

4   Strict lossless and verification
Strict lossless requires direct copying and SHA-256 comparisons. It switches MP3 to Original audio when enabled. If a selection needs encoding, change the format or deselect the item before starting. A failure stops the batch and keeps earlier completed files.
Report shows whether encoded data or PCM at the target precision matched. For MP3, H.264 and AAC encodes, the app decodes the result and records separate source and output fingerprints for verified exports. Verify again checks the saved files. History retains reports when recording is enabled. Copied reports omit folders by default.

5   Export
Press Ctrl+Enter. Open folder shows the results. Matching pairs use the same name and existing files are preserved. Canceling removes temporary output for the current item.

6   Library and queue
Ctrl+D checks the requested formats against files in Save to. Orange labels are name estimates. Green labels require track verification. Fill missing only checks again before writing. Filters limit both selection and export to visible items. Ctrl+H opens local history. Turn off recording there or forget records without deleting media.
Naming and folders supports title, uploader, BV ID, part, part title and date. Folder scans skip the output directory by default. For H.264 encoding you can test and select a hardware encoder. Use the top bar for Light, Dark or System.

Use only media you have permission to process. All processing is local. The app does not access your account.
FFmpeg and FFprobe 9.1 are from Gyan’s Windows essentials build.
Bundled license
{Path.Combine(AppContext.BaseDirectory, "engine", "LICENSE")}
""" : $"""
BilibiliVideoConverter   ·   1.3

1   添加素材
点击队列上方的「B 站源目录」选择已下载视频所在的文件夹，启动时自动扫描，F5 可重新扫描。更换目录时会更新自动加入的项目，保留手动添加的素材。用 Ctrl+O 添加文件，Ctrl+I 添加文件夹，也可以直接拖入。点击右侧「保存位置」下的路径或文件夹图标，可单独更改导出目录。

B 站源目录
{_prefs.Cache}

保存位置
{_output}

在顶栏可以切换樱花粉或天空蓝，以及简体中文或英文。选项会自动保存。扫描和导出期间会暂时停用这些控件。

2   确认名称和轨道
点击每条视频右侧的铅笔，可修改名称或选择音视频轨。优先使用缓存标题，其次是媒体标题和文件名。「视频文件」会包含所选音轨，「音频文件」仅保存独立音频。「同时导出」可分别选择两种文件的格式。

按 Ctrl+F「查找成品」，可以输入部分标题或多个关键词查找当前保存目录中的文件。队列会分别提示同名、带编号或相似的视频与独立音频。点击提示可核对文件或取消勾选此项。外部增删文件后点击「刷新」。文件名匹配不能证明内容一致。

3   选择格式和质量
MP4 默认直接复制兼容轨道，保留原始画面与音质。不兼容的轨道转为 H.264 或 AAC。重新编码可选 CRF（越小画质越高）或自定目标码率。展开「MP4 编码设置」可调整参数。MKV 只直接封装。
「原始音轨」按编码自动选择后缀，M4A 仅复制 AAC 或 ALAC。FLAC、ALAC（.m4a）可无损压缩目标精度的采样，WAV 保存未压缩 PCM。无法恢复源素材已丢失的音质。
MP3 会提取完整音轨，包含人声。CBR 可选择 8–320 kbps 的标准档位。VBR 可选 V0–V9。ABR 可输入 8–320 之间的整数。部分码率需调整采样率，多声道会混为双声道。MP3 是有损格式，无法提高源音质。

4   严格无损与逐轨校验
开启严格无损模式时，MP3 选项会切到「原始音轨」。只复制所选轨道，强制比对 SHA-256。如需转码，请先换格式或取消勾选不兼容的项目。导出中遇到失败会停止队列，已完成的项目保留。
点击每项的「校验报告」查看参考值和输出值。直接复制核对编码数据，转为 FLAC、ALAC、WAV 时核对目标精度的 PCM。MP3、H.264、AAC 转码会完整解码检查，开启校验导出时分别记录源和成品指纹。可点击「重新校验」复核已保存的文件。开启历史记录可留存报告。复制报告默认隐藏目录路径。

5   开始导出
Ctrl+Enter 开始。完成后点击「打开文件夹」。同名文件自动编号，双格式会使用同一名称。取消只清理当前任务的临时文件。

6   管理成品与队列
Ctrl+D 按目标格式深度查重。橙色为文件名推测，绿色表示逐轨核验通过。「只补缺失文件」会在写入前再次检查。全选和导出只针对筛选后可见的项目。Ctrl+H 打开本机历史，可以关闭记录或只移除记录，保留成品。
「文件命名与目录」支持标题、UP 主、BV 号、分 P、分 P 标题和日期。扫描文件夹默认排除保存目录。转为 H.264 时可检测并选择硬件编码器。顶栏可切换浅色、深色或跟随系统。

本软件仅在本地处理文件，不访问账号。请仅处理有权使用的内容。
媒体引擎为 FFmpeg 和 FFprobe 9.1，来自 Gyan 的 Windows essentials 构建。
随附引擎许可文件
{Path.Combine(AppContext.BaseDirectory, "engine", "LICENSE")}
""");
    private void ShowInfo(string caption, string body)
    {
        var text = new TextBox
        {
            Text = body,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(18),
            FontSize = 14,
            FontFamily = FontFamily,
            Foreground = Foreground,
            Background = (System.Windows.Media.Brush)FindResource("Surface"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Style = null,
            VerticalContentAlignment = VerticalAlignment.Top,
            Height = double.NaN
        };
        TextBlock.SetLineHeight(text, 24);
        new Window
        {
            Title = caption,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = text,
            Height = Math.Min(Height - 44, 590),
            Width = Math.Min(Width - 40, 660),
            ShowInTaskbar = false,
            MinWidth = 410,
            MinHeight = 250,
            Icon = Icon
        }.ShowDialog();
    }
}
