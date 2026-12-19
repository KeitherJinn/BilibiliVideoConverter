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

namespace BilibiliVideoConverter;

public partial class MainWindow : Window
{
    private readonly Preferences _prefs = Preferences.Load();
    private readonly ObservableCollection<QueueRow> _rows = [];
    private readonly Engine _engine = new(Path.Combine(AppContext.BaseDirectory, "engine"));
    private CancellationTokenSource? _running;
    private bool _ready, _closing, _bulk, _exporting;
    private string _detail = "";
    private int _lastVideo;
    private string _output = Scanner.DefaultOutput;
    private static Visibility Vis(bool show) => show ? Visibility.Visible : Visibility.Collapsed;
    private OutputKind Kind => Both.IsChecked == true ? OutputKind.Both : Mp4.IsChecked == true ? OutputKind.Mp4 : OutputKind.Mp3;
    private bool Busy => _running != null;

    public MainWindow()
    {
        InitializeComponent();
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
        AudioQuality.ItemsSource = Enumerable.Range(0, 10).Select(x => x == 0 ? "V0  ·  最高" : "V" + x).ToArray();
        Apply(_prefs.Export);
        UpdateList();
    }

    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        var paths = Environment.GetCommandLineArgs().Skip(1).Where(p => File.Exists(p) || Directory.Exists(p)).ToArray();
        if (paths.Length > 0) await Scan(paths);
        else if (Directory.Exists(_prefs.Cache)) await Scan([_prefs.Cache], true);
        else StatusLine("请添加素材，或选择 B 站缓存文件夹");
    }

    private void Apply(ExportSettings spec)
    {
        _ready = false;
        Both.IsChecked = spec.Kind == OutputKind.Both;
        Mp4.IsChecked = spec.Kind == OutputKind.Mp4;
        Mp3.IsChecked = spec.Kind == OutputKind.Mp3;
        AudioModeBox.SelectedIndex = (int)spec.Mp3Mode;
        AudioRate.SelectedIndex = spec.Mp3Mode == AudioMode.Cbr ? Math.Max(0, Array.IndexOf(ExportSettings.StandardRates, spec.Mp3Value)) : 0;
        AudioQuality.SelectedIndex = spec.Mp3Mode == AudioMode.Vbr ? Math.Clamp(spec.Mp3Value, 0, 9) : 0;
        AbrValue.Text = spec.Mp3Mode == AudioMode.Abr ? spec.Mp3Value.ToString() : "256";
        _lastVideo = VideoModeBox.SelectedIndex = (int)spec.Mp4Mode;
        VideoValue.Text = spec.VideoValue.ToString();
        AacModeBox.SelectedIndex = spec.AacKbps == 0 ? 0 : 1;
        AacValue.Text = spec.AacKbps == 0 ? "320" : spec.AacKbps.ToString();
        SetFolder(spec.Directory);
        _ready = true;
        RefreshSettings();
    }

    private static int Numeric(TextBox box, string label)
    {
        if (int.TryParse(box.Text, out int n) && n >= 0) return n;
        throw new ArgumentException($"请输入正确的{label}。");
    }

    private ExportSettings GetSettings()
    {
        var audio = (AudioMode)AudioModeBox.SelectedIndex;
        var video = (VideoMode)VideoModeBox.SelectedIndex;
        int value = audio switch
        {
            AudioMode.Cbr => ExportSettings.StandardRates[AudioRate.SelectedIndex],
            AudioMode.Vbr => AudioQuality.SelectedIndex,
            _ => Kind != OutputKind.Mp4 ? Numeric(AbrValue, "平均码率") : 256
        };
        int quality = Kind == OutputKind.Mp3 || video == VideoMode.Original ? (video == VideoMode.Bitrate ? 8000 : 18) : Numeric(VideoValue, "视频参数");
        int aac = Kind != OutputKind.Mp3 && AacModeBox.SelectedIndex == 1 ? Numeric(AacValue, "AAC 码率") : 0;
        if (Kind != OutputKind.Mp3 && AacModeBox.SelectedIndex == 1 && aac == 0) throw new ArgumentException("AAC 目标码率不能为 0。");
        var result = new ExportSettings(_output, Kind, audio, value, video, quality, aac);
        result.Validate();
        return result;
    }

    private void SaveSettings()
    {
        try { _prefs.Export = GetSettings(); }
        catch (ArgumentException) { _prefs.Export = _prefs.Export with { Directory = _output }; }
        _prefs.Save();
    }

    private void OptionsChanged(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        if (_lastVideo != VideoModeBox.SelectedIndex)
        {
            _lastVideo = VideoModeBox.SelectedIndex;
            VideoValue.Text = _lastVideo == 2 ? "8000" : "18";
        }
        RefreshSettings();
        UpdateList();
    }

    private void RefreshSettings()
    {
        VideoPanel.Visibility = Vis(Kind != OutputKind.Mp3);
        VideoExtra.Visibility = Vis(_lastVideo > 0);
        VideoUnit.Text = _lastVideo == 1 ? "CRF  (0 – 51)" : "kbps";
        AacExtra.Visibility = Vis(AacModeBox.SelectedIndex == 1);
        AudioPanel.Visibility = Vis(Kind != OutputKind.Mp4);
        var mode = (AudioMode)AudioModeBox.SelectedIndex;
        AudioRate.Visibility = Vis(mode == AudioMode.Cbr);
        AudioQuality.Visibility = Vis(mode == AudioMode.Vbr);
        AbrExtra.Visibility = Vis(mode == AudioMode.Abr);
        var hints = new List<string>();
        if (Kind != OutputKind.Mp3 && _lastVideo == 1) hints.Add("CRF 越低画质越高，建议 18。");
        if (Kind != OutputKind.Mp3 && _lastVideo == 2) hints.Add("目标码率按内容浮动，分辨率保持不变。");
        if (Kind == OutputKind.Mp4 && _lastVideo == 0) hints.Add("兼容轨道直接复制，其他轨道转为 H.264 或 AAC。");
        if (Kind != OutputKind.Mp3 && AacModeBox.SelectedIndex == 1) hints.Add("AAC 上限取决于音轨采样率和声道数。");
        if (Kind != OutputKind.Mp4)
            hints.Add(mode switch
            {
                AudioMode.Abr => "输入 8–320 kbps 的整数，实际均值随内容变化。",
                AudioMode.Vbr => "V0 音质最高，V9 文件最小。码率随内容变化。",
                _ when AudioRate.SelectedIndex >= 0 && ExportSettings.StandardRates[AudioRate.SelectedIndex] is 8 or 16 or 24 or 144 =>
                    "该档位会自动匹配较低的采样率。",
                _ => "MP3 为有损编码，建议保留高码率。"
            });
        Hint.Text = string.Join(" ", hints);
    }

    private void UpdateList()
    {
        if (_bulk) return;
        int total = _rows.Count;
        var chosen = _rows.Where(x => x.Selected).ToArray();
        Count.Text = total.ToString();
        SelectAll.IsChecked = chosen.Length == 0 ? false : chosen.Length == total ? true : null;
        ListTools.IsEnabled = total > 0 && !Busy;
        Summary.Text = $"已选 {chosen.Length} 项    ·    {Names.Bytes(chosen.Sum(r => r.Item.Size))}";
        EmptyInfo.Visibility = Vis(total == 0 && !Busy);
        DropButton.Height = total == 0 ? 150 : 70;
        ExportButton.IsEnabled = Busy || chosen.Length > 0;
        if (!Busy)
        {
            int unusable = 0;
            ExportSettings opts;
            try { opts = GetSettings(); }
            catch (ArgumentException) { opts = new ExportSettings(_output, Kind); }
            var notes = new HashSet<string>();
            foreach (var row in chosen)
            {
                if (Exporter.Problem(row.Choice, opts) is { } problem) { notes.Add(problem); unusable++; }
                else if (Exporter.Note(row.Choice, opts) is { Length: > 0 } note) notes.Add(note);
            }
            CompatibilityBox.Visibility = Vis(notes.Count > 0);
            Compatibility.Text = string.Join("\n", notes.Take(3));
            if (unusable > 0) Compatibility.Text = $"{unusable} 项无法按当前格式导出。\n" + Compatibility.Text;
            ExportButton.IsEnabled = chosen.Length > unusable;
            string verb = chosen.Length > 0 && chosen.All(r => r.Status == "已完成") ? "再次导出" : "开始导出";
            ExportText.Text = chosen.Length == 0 ? "开始导出" : $"{verb}  ({chosen.Length})";
            ExportGlyph.Text = "\uE896";
            System.Windows.Automation.AutomationProperties.SetName(ExportButton, verb);
        }
    }

    private void StatusLine(string text, string detail = "", string icon = "\uE72E")
    {
        StatusIcon.Text = icon; Status.Text = text; Status.ToolTip = text;
        _detail = detail;
        MoreStatus.Visibility = Vis(detail.Length > 0);
    }

    private CancellationToken Begin(bool export)
    {
        _running = new CancellationTokenSource();
        _exporting = export;
        Actions.IsEnabled = ListTools.IsEnabled = QueueList.IsEnabled = SettingsPanel.IsEnabled = ResetButton.IsEnabled = DragArea.IsEnabled = false;
        EmptyInfo.Visibility = Visibility.Collapsed;
        Bar.Visibility = Visibility.Visible;
        Bar.Value = 0; Bar.IsIndeterminate = !export;
        ExportButton.IsEnabled = true; ExportGlyph.Text = "\uE71A";
        ExportText.Text = export ? "取消导出" : "停止扫描";
        System.Windows.Automation.AutomationProperties.SetName(ExportButton, ExportText.Text);
        StatusLine(export ? "正在准备导出" : "正在查找媒体文件…", "", "\uE895");
        return _running.Token;
    }

    private void Finish()
    {
        _running?.Dispose(); _running = null;
        Actions.IsEnabled = QueueList.IsEnabled = SettingsPanel.IsEnabled = ResetButton.IsEnabled = DragArea.IsEnabled = true;
        Bar.IsIndeterminate = false; Bar.Visibility = Visibility.Collapsed;
        UpdateList();
        if (_closing) Close();
    }

    private void BindRow(QueueRow row)
    {
        row.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(QueueRow.Selected)) UpdateList(); };
    }

    private async Task Scan(string[] paths, bool refreshCache = false)
    {
        if (Busy) return;
        var ct = Begin(false);
        try
        {
            var progress = new Progress<string>(s => { if (Busy && !ct.IsCancellationRequested) StatusLine(s, "", "\uE721"); });
            var result = await Task.Run(() => new Scanner(_engine).ScanAsync(paths, ct, progress), ct);
            ct.ThrowIfCancellationRequested();
            if (refreshCache)
            {
                var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(paths[0])) + Path.DirectorySeparatorChar;
                var fresh = result.Items.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var stale in _rows.Where(r => r.Item.Source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !fresh.Contains(r.Item.Key)).ToList())
                    _rows.Remove(stale);
            }
            var seen = _rows.ToDictionary(r => r.Item.Key, r => r, StringComparer.OrdinalIgnoreCase);
            int added = 0;
            foreach (var item in result.Items)
            {
                var row = new QueueRow(item);
                if (seen.TryGetValue(item.Key, out var old))
                {
                    if (!refreshCache) continue;
                    row.Selected = old.Selected;
                    if (old.Name != old.Item.Title || old.Video != 0 || old.Audio != 0)
                        row.Edit(old.Name == old.Item.Title ? item.Title : old.Name, Math.Clamp(old.Video, 0, Math.Max(0, item.Videos.Count - 1)), Math.Clamp(old.Audio, 0, Math.Max(0, item.Audios.Count - 1)));
                    BindRow(row);
                    _rows[_rows.IndexOf(old)] = row;
                }
                else { BindRow(row); _rows.Add(row); added++; }
            }
            string msg = result.Items.Count == 0 ? "未找到可用的媒体文件" : refreshCache ? $"已识别 {result.Items.Count} 项  ·  仅在本机处理" :
                added == 0 ? "所选文件已在队列中" : $"已添加 {added} 项  ·  仅在本机处理";
            if (result.Issues.Count > 0)
                StatusLine(msg + $"  ·  {result.Issues.Count} 项提示", string.Join("\n\n", result.Issues.Select(i => i.Path + "\n" + i.Description)), "\uE7BA");
            else StatusLine(msg);
        }
        catch (OperationCanceledException) { StatusLine("已停止扫描"); }
        catch (Exception ex) { StatusLine("扫描失败，请查看详情", ex.Message, "\uE7BA"); }
        finally { Finish(); }
    }

    private async void ExportClick(object sender, RoutedEventArgs e)
    {
        if (Busy)
        {
            ExportButton.IsEnabled = false;
            ExportText.Text = "正在停止…";
            _running!.Cancel(); return;
        }
        var pending = _rows.Where(r => r.Selected).ToList();
        if (pending.Count == 0) return;
        ExportSettings spec;
        try { spec = GetSettings(); }
        catch (ArgumentException ex) { Alert(ex.Message); return; }
        var rejected = pending.Where(row => Exporter.Problem(row.Choice, spec) != null).ToList();
        if (rejected.Count > 0)
        {
            foreach (var row in rejected)
                row.SetState("已跳过", "#A65E13", Exporter.Problem(row.Choice, spec)!);
            pending.RemoveAll(rejected.Contains);
            if (pending.Count == 0) return;
        }
        SaveSettings();
        var token = Begin(true);
        var details = rejected.Select(row => $"{row.Name}\n已跳过 · {row.Extra}").ToList();
        int done = 0, failed = 0, created = 0;
        foreach (var r in pending) r.SetState("等待中");
        try
        {
            var exporter = new Exporter(_engine);
            for (int index = 0; index < pending.Count; index++)
            {
                if (token.IsCancellationRequested) break;
                var row = pending[index];
                var task = row.Choice;
                var current = index;
                bool active = true;
                row.SetState("准备中", "#D63568");
                StatusLine($"正在导出 {index + 1} / {pending.Count}    {task.Name}", "", "\uE896");
                try
                {
                    var progress = new Progress<ExportProgress>(p =>
                    {
                        if (!active || !Busy || token.IsCancellationRequested) return;
                        Bar.Value = (current + p.Fraction) / pending.Count * 100;
                        row.SetState($"{p.Stage}   {p.Fraction:P0}", "#D63568");
                    });
                    var result = await Task.Run(() => exporter.ExportAsync(task, spec, token, progress), token);
                    var paths = new[] { result.Mp4, result.Mp3 }.OfType<string>().ToArray();
                    created += paths.Length;
                    string text = string.Join(Environment.NewLine, paths);
                    if (result.Note.Length > 0) text += "\n" + result.Note;
                    details.Add(text);
                    row.SetState("已完成", "#047D65", text);
                    done++;
                }
                catch (OperationCanceledException) { row.SetState("已取消"); break; }
                catch (Exception ex)
                {
                    failed++;
                    row.SetState("导出失败 · 查看详情", "#C3314A", ex.Message);
                    details.Add(task.Name + "\n" + ex.Message);
                }
                finally { active = false; }
            }
        }
        finally
        {
            foreach (var r in pending.Where(r => r.Status == "等待中")) r.SetState("待导出");
            string text = token.IsCancellationRequested ? $"已停止  ·  完成 {done} 项" :
                failed > 0 ? $"完成 {done} 项  ·  失败 {failed} 项" : $"导出完成  ·  已保存 {created} 个文件";
            if (rejected.Count > 0) text += $"  ·  跳过 {rejected.Count} 项";
            StatusLine(text, string.Join("\n\n", details), failed > 0 || rejected.Count > 0 ? "\uE7BA" : "\uE73E");
            Finish();
        }
    }

    private void SelectAllClick(object sender, RoutedEventArgs e)
    {
        _bulk = true;
        foreach (var row in _rows) row.Selected = SelectAll.IsChecked == true;
        _bulk = false;
        UpdateList();
    }
    private void ClearAll(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        _rows.Clear(); UpdateList(); StatusLine("已清空队列，源文件与导出结果均保留");
    }
    private void Edit(object sender, RoutedEventArgs e)
    {
        if (!Busy && sender is Button { DataContext: QueueRow row })
        {
            new EditWindow(row) { Owner = this }.ShowDialog();
            UpdateList();
        }
    }
    private void Remove(object sender, RoutedEventArgs e)
    {
        if (!Busy && sender is Button { DataContext: QueueRow row })
        {
            _rows.Remove(row); UpdateList(); StatusLine("已从队列移除 1 项");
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
        var dialog = new OpenFileDialog { Title = "选择视频或音频", Multiselect = true, Filter = "媒体文件|" + string.Join(';', Scanner.Extensions.Select(ext => "*" + ext)) + "|所有文件|*.*" };
        if (dialog.ShowDialog(this) == true) await Scan(dialog.FileNames);
    }
    private string? Folder(string title, string location)
    {
        var dialog = new OpenFolderDialog { Title = title, InitialDirectory = Directory.Exists(location) ? location : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) };
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }
    private async void AddFolder(object sender, RoutedEventArgs e)
    {
        if (!Busy && Folder("添加媒体文件夹", _prefs.Cache) is { } path) await Scan([path]);
    }
    private async void ChangeCache(object sender, RoutedEventArgs e)
    {
        if (!Busy && Folder("选择 B 站缓存根目录", _prefs.Cache) is { } path)
        {
            _prefs.Cache = path;
            SaveSettings();
            await Scan([path], true);
        }
    }
    private async void Rescan(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        if (!Directory.Exists(_prefs.Cache)) { ChangeCache(sender, e); return; }
        await Scan([_prefs.Cache], true);
    }
    private void SetFolder(string path)
    {
        _output = path;
        OutputLocation.ToolTip = path;
        var leaf = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
        string shortPath = string.IsNullOrEmpty(parent) ? path : Path.Combine("…", Path.GetFileName(parent), leaf);
        OutputSummary.Text = path.Length <= 32 ? path : shortPath.Length <= 34 ? shortPath : Path.Combine("…", leaf);
    }
    private void ChooseOutput(object sender, RoutedEventArgs e)
    {
        if (Folder("选择保存位置", _output) is not { } path) return;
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
    private void Reset(object sender, RoutedEventArgs e) { Apply(new ExportSettings(_output)); UpdateList(); }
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
        if (!Busy) { SaveSettings(); return; }
        e.Cancel = true;
        if (_exporting && MessageBox.Show(this, "停止当前导出并关闭？已完成的文件会保留。", "正在导出", MessageBoxButton.YesNo,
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
    private void Alert(string text) => MessageBox.Show(this, text, "Bilibili Video Converter", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Detail(object sender, RoutedEventArgs e) => ShowInfo("任务详情", _detail);
    private void Help(object sender, RoutedEventArgs e) => ShowInfo("使用说明", $"""
Bilibili Video Converter   ·   1.0

1   添加素材
启动时会自动扫描当前 B 站缓存目录。F5 可重新扫描。点击「添加素材」可修改缓存位置、选择本地视频（Ctrl+O）或整个文件夹（Ctrl+I）。也可以直接拖入文件。请选择已下载完成、可正常读取的本地媒体。

当前缓存目录
{_prefs.Cache}

2   确认名称和轨道
点击每条视频右侧的铅笔，可修改名称或选择音视频轨。优先使用缓存标题，其次是媒体标题和文件名。只有音频时选择 MP3，只有画面时可导出无声 MP4。

3   选择格式和质量
MP4 默认直接复制兼容轨道，保留原始画面与音质。不兼容的轨道转为 H.264 或 AAC。重新编码可选 CRF（越小画质越高）或自定目标码率。实际平均码率受编码器和内容影响。
MP3 会提取完整音轨，包含人声。CBR 可选择 8–320 kbps 的标准档位。VBR 可选 V0–V9。ABR 可输入 8–320 之间的整数。部分码率需调整采样率，多声道会混为双声道。MP3 是有损格式，无法提高源音质。

4   开始导出
Ctrl+Enter 开始。完成后点击「打开文件夹」。同名文件自动编号，双格式会使用同一名称。取消只清理当前任务的临时文件。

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
            Background = System.Windows.Media.Brushes.White,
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
