using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

internal enum JobState { Ready, AudioOnly, Silent, Waiting, Preparing, Exporting, Completed, Canceled, Failed, Skipped }

public sealed class QueueRow : INotifyPropertyChanged
{
    private bool _selected = true;
    public QueueRow(MediaItem item, bool fromSource = false)
    {
        Item = item;
        FromSource = fromSource;
        Name = item.Title;
        Cover = LoadCover(item.Cover);
        if (item.Videos.Count == 0) SetState(JobState.AudioOnly, "#7761B1");
        else if (item.Audios.Count == 0) SetState(JobState.Silent, "#A65E13");
    }
    public MediaItem Item { get; }
    public string Name { get; private set; }
    internal bool FromSource { get; }
    internal JobState State { get; private set; }
    private string _extra = "";
    private string _preview = "";
    private string? _problem;
    private string _tone = "#697C96";
    public ExportResult? Report { get; private set; }
    public bool HasReport => Report != null;
    public string? CheckError { get; private set; }
    public string Status => CheckError != null ? Pick("复核失败", "Check failed")
        : _problem != null ? Pick("当前格式不兼容", "Incompatible format") : State switch
    {
        JobState.AudioOnly => Pick("仅音频", "Audio only"),
        JobState.Silent => Pick("无音轨", "No audio"),
        JobState.Waiting => Pick("等待中", "Waiting"),
        JobState.Preparing => Pick("准备中", "Preparing"),
        JobState.Exporting => _extra,
        JobState.Completed => Pick("已完成", "Completed"),
        JobState.Canceled => Pick("已取消", "Canceled"),
        JobState.Failed => Pick("导出失败 · 查看详情", "Export failed · See details"),
        JobState.Skipped => Pick("已跳过", "Skipped"),
        _ => _preview.Length == 0 ? Pick("待导出", "Ready") : _preview
    };
    public string Extra => CheckError ?? _problem ?? (_extra.Length == 0 ? Status : _extra);
    public string Tone => CheckError != null ? "#C3314A" : _problem != null ? "#A65E13" : _tone;
    public int Video { get; private set; }
    public int Audio { get; private set; }
    public BitmapSource? Cover { get; }
    public string SourceKind => Item.IsCache ? Pick("B 站缓存", "Bilibili cache") : Pick("本地文件", "Local file");
    public Selection Choice => new(Item, Video, Audio, Name);
    public string Time => Names.Clock(Math.Max(Choice.Video?.Duration ?? 0, Choice.Audio?.Duration ?? 0));
    public string Description => string.Join("\n", new[] { Choice.Video?.Display, Choice.Audio?.Display, Item.Source }.Where(s => s != null));
    public string Details
    {
        get
        {
            var parts = new List<string>();
            if (Choice.Video is { } v) { parts.Add($"{v.Width} × {v.Height}"); parts.Add(v.CodecName); }
            if (Choice.Audio is { } a) { parts.Add($"{a.CodecName}  {a.SampleRate / 1000d:0.##} kHz"); }
            parts.Add(Names.Bytes(Item.Size));
            return string.Join("   ·   ", parts);
        }
    }
    public bool Selected
    {
        get => _selected;
        set
        {
            if (value == _selected) return;
            _selected = value;
            PropertyChanged?.Invoke(this, new(nameof(Selected)));
        }
    }
    public void Edit(string title, int video, int audio)
    {
        Name = Names.Title(title);
        Video = video; Audio = audio;
        SetState(JobState.Ready);
    }
    internal void SetState(JobState state, string color = "#697C96", string extra = "")
    {
        State = state; _tone = color; _extra = extra;
        if (state != JobState.Completed) { Report = null; CheckError = null; }
        _problem = null;
        RefreshText();
    }
    internal void SetPreview(string formats, string? problem)
    {
        if (_preview == formats && _problem == problem) return;
        _preview = formats;
        _problem = problem;
        RefreshText();
    }
    internal void SetReport(ExportResult report, string? error = null)
    {
        Report = report;
        CheckError = error;
        _extra = string.Join(Environment.NewLine, report.Files.Select(f => f.Path));
        RefreshText();
    }
    internal void RefreshText() => PropertyChanged?.Invoke(this, new(null));
    public event PropertyChangedEventHandler? PropertyChanged;

    private static BitmapSource? LoadCover(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > 16 * 1024 * 1024 || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            using var stream = info.OpenRead();
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 320;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }
}
