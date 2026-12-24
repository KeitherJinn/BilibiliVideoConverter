using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

public partial class HistoryWindow : Window
{
    private readonly Preferences _prefs;
    private readonly Engine _engine;
    private readonly HistoryStore _store;
    private readonly CancellationTokenSource _closing = new();
    private HistoryRow[] _all = [];
    private bool _ready;

    internal HistoryWindow(Preferences prefs, Engine engine)
    {
        _prefs = prefs;
        _engine = engine;
        _store = new(prefs.HistoryPath);
        InitializeComponent();
        RecordBox.IsChecked = prefs.RecordHistory;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 18);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 18);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        QueryBox.Focus();
        await ReloadAsync();
    }

    private void OnClosed(object? sender, EventArgs e) => _closing.Cancel();
    private void Dismiss(object sender, RoutedEventArgs e) => Close();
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

    private void ToggleRecording(object sender, RoutedEventArgs e)
    {
        _prefs.RecordHistory = RecordBox.IsChecked == true;
        _prefs.Save();
    }

    private async void Refresh(object sender, RoutedEventArgs e) => await ReloadAsync();
    internal async Task ReloadAsync()
    {
        var token = _closing.Token;
        _ready = RefreshButton.IsEnabled = ClearButton.IsEnabled = false;
        HistoryList.ItemsSource = null;
        EmptyText.Text = "";
        ResultsText.Text = Pick("正在读取历史记录…", "Reading local history…");
        try
        {
            var records = await Task.Run(() => _store.Read(token: token).Select(entry =>
            {
                token.ThrowIfCancellationRequested();
                return new HistoryRow(entry, File.Exists(entry.File.Path), entry.Unchanged());
            }).ToArray(), token);
            token.ThrowIfCancellationRequested();
            _all = records;
            ClearButton.IsEnabled = records.Length > 0;
            _ready = true;
            UpdateResults();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            ResultsText.Text = Pick("历史库暂时不可用，仍可正常导出。", "History unavailable. You can still export.");
            EmptyText.Text = ex.Message;
        }
        finally { RefreshButton.IsEnabled = true; }
    }

    private void Filter(object sender, RoutedEventArgs e)
    {
        if (_ready) UpdateResults();
    }

    private void UpdateResults()
    {
        string[] words = QueryBox.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var found = _all.Where(row => KindBox.SelectedIndex switch
        {
            1 => row.Entry.Video,
            2 => !row.Entry.Video,
            3 => !row.Unchanged,
            4 => !row.Entry.VerifiedUtc.HasValue,
            _ => true
        }).Where(row => words.All(w => row.SearchText.Contains(w, StringComparison.OrdinalIgnoreCase))).ToArray();
        HistoryList.ItemsSource = found;
        if (found.Length > 0) HistoryList.ScrollIntoView(found[0]);
        int video = found.Count(r => r.Entry.Video), audio = found.Length - video;
        ResultsText.Text = Pick($"共 {_all.Length} 条记录    ·    当前显示 {found.Length}    ·    视频 {video}    音频 {audio}",
            $"{_all.Length} records    ·    Showing {found.Length}    ·    Video {video}    Audio {audio}");
        EmptyText.Text = found.Length != 0 ? "" : _all.Length > 0
            ? Pick("没有符合条件的记录。", "No matching records.")
            : Pick("还没有历史记录。开启记录后，已导出的文件会出现在这里。",
                "No history yet. Enable recording to see future exports here.");
    }

    private async void Report(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: HistoryRow item }) return;
        var entry = item.Entry;
        var row = ReportRow(entry);
        var dialog = new ReportWindow(row, _engine) { Owner = this };
        dialog.ShowDialog();
        if (!dialog.CheckedFiles) return;
        if (row.CheckError == null && _prefs.RecordHistory)
        {
            try { await Task.Run(() => _store.RecordCheck(entry, row.Report!.Files.Single())); }
            catch (Exception ex) { ShowError(ex.Message); }
        }
        await ReloadAsync();
    }

    internal static QueueRow ReportRow(HistoryEntry entry)
    {
        var sources = entry.File.Tracks.Select(t => t.Track.Source).ToArray();
        var row = new QueueRow(new(entry.SourceKey, entry.Title, sources[0].File.Path, false,
            sources.Where(t => t.Video).ToArray(), sources.Where(t => !t.Video).ToArray()));
        row.SetReport(entry.Report);
        return row;
    }

    private void Reveal(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: HistoryRow row }) return;
        try
        {
            var path = row.Entry.File.Path;
            if (!File.Exists(path)) throw new FileNotFoundException();
            Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = false, ArgumentList = { "/select,", path } });
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException)
        { ShowError(Pick("无法定位该文件，请刷新后重试。", "Cannot locate this file. Refresh and try again.")); }
    }

    private async void Forget(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: HistoryRow row }) await ForgetAsync(row.Entry.Id);
    }
    private async void ClearHistory(object sender, RoutedEventArgs e) => await ForgetAsync(null);
    private async Task ForgetAsync(long? id)
    {
        var prompt = id == null ? Pick("清空所有历史记录，包括当前筛选以外的记录？", "Clear all history, including records hidden by the filter?")
            : Pick("移除这条历史记录？", "Forget this record?");
        if (MessageBox.Show(this, prompt + "\n" + FindResource("Ui.KeepFiles"), Title, MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        ClearButton.IsEnabled = HistoryList.IsEnabled = RefreshButton.IsEnabled = false;
        try { await Task.Run(() => _store.Forget(id)); }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { HistoryList.IsEnabled = true; }
        await ReloadAsync();
    }

    private void ShowError(string message)
    {
        if (!_closing.IsCancellationRequested) MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private sealed record HistoryRow(HistoryEntry Entry, bool Exists, bool Unchanged)
    {
        public string Icon => Entry.Video ? "\uE714" : "\uE8D6";
        public string Extension => Path.GetExtension(Entry.File.Path).TrimStart('.').ToUpperInvariant();
        public bool Verified => Unchanged && Entry.VerifiedUtc.HasValue;
        public string State => !Exists ? Pick("未找到", "Missing") : !Unchanged ? Pick("文件已变化", "Changed")
            : Verified ? Pick("曾核验通过", "Verified on record") : Pick("未校验", "Unchecked");
        public string CheckTime => Entry.VerifiedUtc is { } date
            ? Pick("上次校验  ", "Last check  ") + date.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
            : State;
        public string SearchText { get; } = string.Join(" ", Entry.Title, Entry.OriginalTitle, Entry.BvId, Entry.Uploader, Entry.Part, Entry.File.Path);
        public string Info => string.Join("   ·   ", new[] { Entry.SavedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
            Entry.BvId, Entry.Part, Entry.Uploader, Names.Bytes(Entry.Size) }.Where(s => s.Length != 0));
        public string Settings
        {
            get
            {
                var spec = Entry.Options;
                var tags = new List<string>();
                if (Entry.Discovered) tags.Add(Pick("已复用", "Reused"));
                if (spec.StrictLossless) tags.Add(Pick("严格无损", "Strict lossless"));
                foreach (var check in Entry.File.Tracks)
                {
                    var track = check.Track;
                    string codec = track.Codec.ToUpperInvariant();
                    string transfer = track.Method switch
                    {
                        Transfer.Copy => Pick("直接复制", "Copy"),
                        Transfer.Pcm => track.PcmCodec ?? "PCM",
                        _ when track.Source.Video => VideoEncoding.Id(spec.Encoder) + (spec.Mp4Mode switch
                        {
                            VideoMode.Quality => (spec.Encoder == VideoEncoder.Software ? " CRF " : " QP ") + spec.VideoValue,
                            VideoMode.Bitrate => $" {spec.VideoValue} kbps",
                            _ => ""
                        }),
                        _ when track.Codec == "mp3" => spec.Mp3Mode == AudioMode.Vbr ? "V" + spec.Mp3Value
                            : $"{spec.Mp3Mode.ToString().ToUpperInvariant()} {spec.Mp3Value} kbps",
                        _ => spec.AacKbps > 0 ? $"{spec.AacKbps} kbps" : Pick("自动", "Auto")
                    };
                    tags.Add(codec + " " + transfer);
                }
                return string.Join("   ·   ", tags);
            }
        }
    }
}
