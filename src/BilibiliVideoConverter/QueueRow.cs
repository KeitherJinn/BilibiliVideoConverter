using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

internal enum JobState { Ready, AudioOnly, Silent, Waiting, Preparing, Exporting, Completed, Canceled, Failed, Skipped }

internal enum QueueKind { Pending = 1, Existing, Partial, Failed }

public sealed class QueueRow : INotifyPropertyChanged
{
    private bool _selected = true;
    public QueueRow(MediaItem item, bool fromSource = false)
    {
        Item = item;
        FromSource = fromSource;
        Name = item.Title;
        _cover = new(() => LoadCover(item.Cover));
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
    public IReadOnlyList<ExportMatch> Matches { get; private set; } = [];
    public bool HasMatches => Matches.Count != 0;
    public bool Compact { get; private set; }
    public void SetCompact(bool value)
    {
        if (Compact == value) return;
        Compact = value;
        RefreshText();
    }
    public DuplicateReview? Review { get; private set; }
    public string? ReviewError { get; private set; }
    public bool ShowEvidence => HasMatches || Review != null || ReviewError != null;
    public bool Verified => Review?.Confirmed.Count > 0 && CheckError == null;
    public bool Suspect => HasMatches && (Review == null || Review.Warnings.Count > 0 || Matches.Any(m => !m.Verified));
    public bool MissingVideo { get; private set; }
    public bool MissingAudio { get; private set; }
    internal QueueKind Category { get; private set; } = QueueKind.Pending;
    private static object Color(string key) => System.Windows.Application.Current.FindResource(key);
    public object EvidenceFill => Color(IsGreen ? "PositiveFill" : IsGray ? "TagBackground" : "CautionFill");
    public object EvidenceInk => Color(ReviewError != null ? "Failure" : IsGreen ? "Positive" : IsGray ? "TagText" : "Caution");
    private bool IsGreen => Verified && Review!.Complete;
    private bool IsGray => Review is { Confirmed.Count: 0 } && !HasMatches;
    public string MatchLabel => ReviewError != null ? Pick("查重失败 · 查看原因", "Check failed · Details")
        : Review != null ? CheckError != null ? Pick("需重新核验", "Check again")
        : Review.Complete ? Pick("已核验 · 成品齐全", "Verified · Complete")
        : Review.Partial ? Review.Missing == OutputKind.Video ? Pick("音频已核验 · 仅缺视频", "Audio verified · Video missing")
            : Pick("视频已核验 · 仅缺音频", "Video verified · Audio missing")
        : Review.Warnings.Count > 0 || HasMatches ? Pick("需导出 · 未确认重复", "No verified match") : Pick("未发现成品", "No match")
        : string.Join("  ·  ", new[] { Label(true), Label(false) }.Where(s => s.Length > 0));
    public string MatchTip => ReviewError ?? (Review != null ? string.Join("\n", new[] { MatchLabel }
        .Concat(Review.Confirmed.Select(c => Path.GetFileName(c.File.Path) + " · SHA-256"))
        .Concat(Review.Warnings.Take(3))) : Pick("按文件名匹配，点击核对。", "Filename matches. Click to review.") + "\n" +
        string.Join("\n", Matches.Take(5).Select(m => Path.GetFileName(m.Path))) + (Matches.Count > 5 ? "\n…" : ""));
    private string Label(bool video)
    {
        var first = Matches.FirstOrDefault(m => m.Video == video);
        if (first == null) return "";
        string type = video ? Pick("视频", "Video") : Pick("音频", "Audio");
        return first.Kind switch
        {
            MatchKind.History => Pick("历史" + type, type + " (history)"),
            MatchKind.Exact => Pick("同名" + type, type + " (same name)"),
            MatchKind.Numbered => Pick("带编号" + type, type + " (numbered)"),
            _ => Pick("相似" + type, type + " (similar)")
        };
    }
    internal void SetReview(DuplicateReview? review, string? error = null)
    {
        if (review == null && Matches.Any(m => m.Verified))
            Matches = Matches.Where(m => m.Kind != MatchKind.Verified).Select(m => m with { Verified = false }).ToArray();
        Review = review;
        ReviewError = error;
        RefreshText();
    }

    internal void Classify(ExportSettings options)
    {
        var preview = Exporter.Extensions(Choice, options);
        bool Included(bool video, string? ext) => Review != null
            ? Review.Confirmed.Any(c => c.Video == video)
            : ext != null && Matches.Any(m => m.Video == video && Path.GetExtension(m.Path).Equals(ext, StringComparison.OrdinalIgnoreCase));
        bool video = options.WantsVideo && Included(true, preview.Video);
        bool audio = options.WantsAudio && Included(false, preview.Audio);
        MissingVideo = options.Kind == OutputKind.Both && !video && audio;
        MissingAudio = options.Kind == OutputKind.Both && !audio && video;
        Category = State == JobState.Failed || CheckError != null || ReviewError != null ? QueueKind.Failed
            : MissingVideo || MissingAudio ? QueueKind.Partial
            : video || audio ? QueueKind.Existing : QueueKind.Pending;
    }

    // Keep a selected stream by file and stream index. Never silently repoint an
    // explicit choice when new tracks change the scanner's quality ordering.
    internal bool Restore(QueueRow previous)
    {
        Selected = previous.Selected;
        Name = previous.Name == previous.Item.Title ? Item.Title : previous.Name;
        int Find(Track? old, IReadOnlyList<Track> tracks)
        {
            if (old == null) return 0;
            for (int i = 0; i < tracks.Count; i++)
                if (tracks[i].Index == old.Index && string.Equals(old.File.Path, tracks[i].File.Path, StringComparison.OrdinalIgnoreCase))
                    return i;
            return -1;
        }
        int video = Find(previous.Choice.Video, Item.Videos), audio = Find(previous.Choice.Audio, Item.Audios);
        Video = Math.Max(0, video);
        Audio = Math.Max(0, audio);
        if (video < 0 || audio < 0)
        {
            Selected = false;
            SetState(JobState.Skipped, "#A65E13", Pick("原轨道已移除，请重新选轨。", "A track disappeared. Select tracks again."));
            return false;
        }
        if (previous.Choice.Video?.File == Choice.Video?.File && previous.Choice.Audio?.File == Choice.Audio?.File)
        {
            State = previous.State;
            _tone = previous._tone;
            _extra = previous._extra;
            Report = previous.Report;
            CheckError = previous.CheckError;
            Review = previous.Review;
            ReviewError = previous.ReviewError;
        }
        return true;
    }

    internal void SetMatches(IReadOnlyList<ExportMatch> matches)
    {
        if (Matches.SequenceEqual(matches)) return;
        Matches = matches;
        RefreshText();
    }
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
    public object Tone => CheckError != null || State == JobState.Failed ? Color("Failure")
        : _problem != null || _tone == "#A65E13" ? Color("Caution")
        : State == JobState.Completed && Report?.Verified == true ? Color("Positive")
        : State is JobState.Preparing or JobState.Exporting ? Color("Accent") : Color("Muted");
    public int Video { get; private set; }
    public int Audio { get; private set; }
    private readonly Lazy<BitmapSource?> _cover;
    public BitmapSource? Cover => Compact ? null : _cover.Value;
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
        Review = null;
        SetState(JobState.Ready);
    }
    internal void SetState(JobState state, string color = "#697C96", string extra = "")
    {
        State = state; _tone = color; _extra = extra;
        if (state != JobState.Completed) { Report = null; CheckError = null; Review = null; ReviewError = null; }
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
