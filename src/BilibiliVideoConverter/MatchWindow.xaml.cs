using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class MatchWindow : Window
{
    private readonly MainWindow _main;
    private readonly QueueRow? _row;
    private CancellationTokenSource? _search;
    private bool _ready, _closed;
    internal Task SearchTask { get; private set; } = Task.CompletedTask;

    public MatchWindow(MainWindow main, QueueRow? row)
    {
        _main = main;
        _row = row;
        InitializeComponent();
        FolderPath.ToolTip = FolderPath.Text = main.OutputFolder;
        QueryBox.Text = row?.Name ?? "";
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 18);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 18);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        QueryBox.Focus();
        QueryBox.SelectAll();
        await ReloadAsync();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _closed = true;
        _search?.Cancel();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            QueryBox.Focus();
            QueryBox.SelectAll();
            e.Handled = true;
        }
        if (e.Key == Key.F5 && RefreshButton.IsEnabled)
        {
            Refresh(sender, e);
            e.Handled = true;
        }
    }

    private async void Refresh(object sender, RoutedEventArgs e) => await ReloadAsync();
    internal Task ReloadAsync() => SearchTask = ReloadCoreAsync();

    private async Task ReloadCoreAsync()
    {
        _ready = RefreshButton.IsEnabled = false;
        _search?.Cancel();
        ClearResults();
        ResultsText.Text = Pick("正在读取保存目录…", "Reading the output folder…");
        await _main.RefreshMatchesAsync();
        if (_closed) return;
        RefreshButton.IsEnabled = true;
        _ready = true;
        await ShowResultsAsync(false);
    }

    private void ClearResults()
    {
        ReviewText.Visibility = AliasText.Visibility = DeselectButton.Visibility = Visibility.Collapsed;
        MatchList.ItemsSource = null;
        EmptyText.Text = "";
    }

    private void QueryChanged(object sender, RoutedEventArgs e)
    {
        if (_ready && !_closed) SearchTask = ShowResultsAsync(sender == QueryBox);
    }

    private async Task ShowResultsAsync(bool delay)
    {
        _search?.Cancel();
        using var operation = new CancellationTokenSource();
        _search = operation;
        var token = operation.Token;
        ClearResults();
        var index = _main.MatchIndex;
        if (index == null || index.FolderMissing)
        {
            ResultsText.Text = Pick("无法检查成品", "Cannot check exports");
            EmptyText.Text = index == null ? Pick("无法读取保存目录，请检查访问权限后刷新。", "Cannot read this folder. Check permissions and refresh.")
                : Pick("保存目录尚不存在。首次导出时会创建该目录。", "The output folder is missing. It will be created on export.");
            _search = null;
            return;
        }
        ResultsText.Text = Pick("正在查找…", "Searching…");
        try
        {
            if (delay) await Task.Delay(150, token);
            string query = QueryBox.Text.Trim();
            int kind = KindBox.SelectedIndex;
            bool forRow = _row != null && query == _row.Name;
            var rowFiles = forRow ? _row!.Matches : null;
            var results = await Task.Run(() =>
            {
                var files = rowFiles ?? index.Search(query, token);
                return files.Where(f => kind == 0 || f.Video == (kind == 1)).Select(f => new Result(f)).ToArray();
            }, token);
            if (token.IsCancellationRequested) return;
            MatchList.ItemsSource = results;
            if (results.Length > 0) MatchList.ScrollIntoView(results[0]);
            int video = results.Count(r => r.File.Video), audio = results.Length - video;
            ResultsText.Text = Pick($"视频 {video}  ·  独立音频 {audio}", $"Video: {video}  ·  Audio: {audio}");
            if (index.Unreadable > 0) ResultsText.Text += Pick($"  ·  {index.Unreadable} 个文件不可读", $"  ·  Unreadable: {index.Unreadable}");
            if (results.Length == 0)
                EmptyText.Text = Pick("没有匹配的文件。可缩短关键词或选择全部类型。", "No files found. Try fewer keywords or all file types.");
            if (forRow && _row != null)
            {
                if (_row.Review is { } review)
                {
                    ReviewText.Visibility = Visibility.Visible;
                    ReviewText.ToolTip = _row.MatchTip;
                    ReviewText.Text = _row.MatchLabel + (review.Warnings.Count > 0 ? "  ·  " + review.Warnings[0] : "");
                    ReviewText.SetResourceReference(ForegroundProperty, review.Complete ? "Positive" : "Caution");
                }
                if (_row.Name != _row.Item.Title)
                {
                    AliasText.Visibility = Visibility.Visible;
                    AliasText.ToolTip = AliasText.Text = Pick("同时匹配原标题  ", "Also matching original title  ") + _row.Item.Title;
                }
                if (_row.Selected && results.Length > 0) DeselectButton.Visibility = Visibility.Visible;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (ArgumentException)
        {
            if (!token.IsCancellationRequested) ResultsText.Text = Pick("请更换搜索词。", "Try a different search term.");
        }
        finally { if (_search == operation) _search = null; }
    }

    private void Reveal(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Result result }) return;
        try
        {
            if (!File.Exists(result.Path)) throw new FileNotFoundException();
            Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = false, ArgumentList = { "/select,", result.Path } });
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, Pick("无法定位该文件，请刷新后重试。", "Cannot locate this file. Refresh and try again."),
                Title, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Deselect(object sender, RoutedEventArgs e)
    {
        if (_row == null || DeselectButton.Visibility != Visibility.Visible) return;
        _row.Selected = false;
        Close();
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Close();

    private sealed record Result(ExportMatch File)
    {
        public string Path => File.Path;
        public string FileName => System.IO.Path.GetFileName(Path);
        public string Icon => File.Video ? "\uE714" : "\uE8D6";
        public string Detail => $"{Names.Bytes(File.Size)}  ·  {File.ModifiedUtc.ToLocalTime():yyyy-MM-dd HH:mm}";
        public bool Verified => File.Verified;
        public string Reason => (File.Video ? Pick("视频", "Video") : Pick("音频", "Audio")) + (File.Verified ? Pick(" · 已核验", " · Verified") : File.Kind switch
        {
            MatchKind.History => Pick(" · 历史记录", " · From history"),
            MatchKind.Exact => Pick(" · 同名", " · Same name"),
            MatchKind.Numbered => Pick(" · 带编号", " · Numbered"),
            MatchKind.Similar => Pick(" · 相似标题", " · Similar"),
            MatchKind.Contains => Pick(" · 关键词", " · Keyword"),
            _ => ""
        });
    }
}
