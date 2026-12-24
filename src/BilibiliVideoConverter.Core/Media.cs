using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace BilibiliVideoConverter.Core;

// Keep the numeric keys of the 1.0 preferences (Both, MP4, MP3).
public enum OutputKind { Both = 0, Video = 1, Audio = 2 }
public enum VideoFormat { Mp4, Mkv }
public enum AudioFormat { Mp3, Original, M4a, Flac, Wav, Alac }
public enum AudioMode { Cbr, Vbr, Abr }
public enum VideoMode { Original, Quality, Bitrate }
public enum VideoEncoder { Software, Nvidia, Intel, Amd }

public sealed record ExportSettings(
    string Directory, OutputKind Kind = OutputKind.Both,
    AudioMode Mp3Mode = AudioMode.Cbr, int Mp3Value = 320,
    VideoMode Mp4Mode = VideoMode.Original, int VideoValue = 18,
    int AacKbps = 0, VideoFormat Container = VideoFormat.Mp4,
    AudioFormat Sound = AudioFormat.Mp3, bool StrictLossless = false, bool VerifyHashes = true)
{
    [JsonIgnore] public bool WantsVideo => Kind != OutputKind.Audio;
    [JsonIgnore] public bool WantsAudio => Kind != OutputKind.Video;
    [JsonIgnore] public bool WantsMp4 => WantsVideo && Container == VideoFormat.Mp4;
    [JsonIgnore] public bool EncodesMp3 => WantsAudio && Sound == AudioFormat.Mp3 && !StrictLossless;
    public string NameTemplate { get; init; } = FileNaming.Default;
    public VideoEncoder Encoder { get; init; }
    public bool FillMissing { get; init; }
    [JsonIgnore] public bool CheckHashes => StrictLossless || FillMissing || VerifyHashes;
    public static readonly int[] StandardRates = [320, 256, 224, 192, 160, 144, 128, 112, 96, 80, 64, 56, 48, 40, 32, 24, 16, 8];

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Directory) || !Path.IsPathFullyQualified(Directory))
            throw new ArgumentException(MediaText.Pick("请选择完整的输出文件夹路径。", "Specify a full path for the output folder."));
        if (!Enum.IsDefined(Kind) || !Enum.IsDefined(Mp3Mode) || !Enum.IsDefined(Mp4Mode) ||
            !Enum.IsDefined(Container) || !Enum.IsDefined(Sound) || !Enum.IsDefined(Encoder))
            throw new ArgumentException(MediaText.Pick("导出选项无效，请重新选择。", "Invalid export settings. Check your selections."));
        FileNaming.Validate(NameTemplate);
        if (WantsMp4 && !StrictLossless && Encoder != VideoEncoder.Software && Mp4Mode == VideoMode.Quality && VideoValue == 0)
            throw new ArgumentException(MediaText.Pick("硬件编码质量范围为 1–51。CRF 0 请选 CPU。", "Hardware quality ranges from 1 to 51. Use CPU for CRF 0."));
        if (EncodesMp3 && Mp3Mode == AudioMode.Cbr && !StandardRates.Contains(Mp3Value))
            throw new ArgumentException(MediaText.Pick("请选择标准的 MP3 固定码率。", "Select a standard MP3 constant bitrate."));
        if (EncodesMp3 && Mp3Mode == AudioMode.Abr && Mp3Value is < 8 or > 320)
            throw new ArgumentException(MediaText.Pick("MP3 平均码率需在 8 到 320 kbps 之间。", "Set the average MP3 bitrate between 8 and 320 kbps."));
        if (EncodesMp3 && Mp3Mode == AudioMode.Vbr && Mp3Value is < 0 or > 9)
            throw new ArgumentException(MediaText.Pick("MP3 音质等级需在 V0 到 V9 之间。", "Select an MP3 quality level from V0 to V9."));
        if (WantsMp4 && Mp4Mode == VideoMode.Quality && VideoValue is < 0 or > 51)
            throw new ArgumentException(MediaText.Pick("H.264 的 CRF 范围为 0 到 51。", "Set the H.264 CRF between 0 and 51."));
        if (WantsMp4 && Mp4Mode == VideoMode.Bitrate && VideoValue is < 1 or > 2_000_000)
            throw new ArgumentException(MediaText.Pick("请输入 1 到 2,000,000 kbps 的视频目标码率。",
                "Enter a video target bitrate between 1 and 2,000,000 kbps."));
        if (WantsMp4 && AacKbps is < 0 or > 4608)
            throw new ArgumentException(MediaText.Pick("请选择保留原音轨，或输入 1 到 4608 kbps 的 AAC 目标码率。",
                "Keep the original audio track or enter an AAC target bitrate between 1 and 4,608 kbps."));
    }

    // Native AAC-LC accepts 6144 bits per channel per 1024 samples.
    public static int MaxAac(Track track) =>
        Math.Clamp(track.SampleRate, 7350, 96000) * Math.Clamp(track.Channels, 1, 8) * 6 / 1000;

    // MPEG-2/2.5 and MPEG-1 use different CBR tables. LAME otherwise silently rounds.
    public int SampleRate(int input)
    {
        int[] low = [16000, 22050, 24000], high = [32000, 44100, 48000];
        int[] rates = Mp3Mode switch
        {
            AudioMode.Cbr when Mp3Value is 8 or 16 or 24 or 144 => low,
            AudioMode.Abr when Mp3Value < 32 => low,
            AudioMode.Cbr when Mp3Value > 160 => high,
            AudioMode.Abr when Mp3Value > 160 => high,
            _ => [.. low, .. high]
        };
        if (input is 8000 or 11025 or 12000 && (Mp3Mode == AudioMode.Vbr || Mp3Value <= 64))
            return input;
        return rates.MinBy(r => Math.Abs(r - (input > 0 ? input : 48000)));
    }
}

public sealed record MediaFile(string Path, long Size, long Modified, int Prefix)
{
    public string Input => Prefix == 0 ? Path : $"subfile,,start,{Prefix},end,{Size},,:{Path}";

    public static MediaFile Open(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException(MediaText.Pick("找不到源文件，请重新扫描。", "Source file not found. Scan again."), path);
        if (info.Length == 0) throw new InvalidDataException(MediaText.Pick("文件为空，请等待下载完成。", "The file is empty. Wait for the download to finish."));
        int offset = 0;
        if (info.Extension.Equals(".m4s", StringComparison.OrdinalIgnoreCase))
        {
            using var stream = info.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            Span<byte> data = stackalloc byte[64];
            int read = stream.Read(data);
            for (int i = 0; i + 8 <= read && i <= 32; i++)
            {
                var tag = data.Slice(i + 4, 4);
                if (tag.SequenceEqual("ftyp"u8) || tag.SequenceEqual("styp"u8) || tag.SequenceEqual("moov"u8))
                {
                    offset = i;
                    break;
                }
                if (data[i] != (byte)'0') break;
            }
        }
        return new MediaFile(info.FullName, info.Length, info.LastWriteTimeUtc.Ticks, offset);
    }

    public void CheckUnchanged()
    {
        var f = new FileInfo(Path);
        if (!f.Exists || f.Length != Size || f.LastWriteTimeUtc.Ticks != Modified)
            throw new IOException(MediaText.Pick("源文件已移动或发生变化，请重新扫描。", "The source file has moved or changed. Scan again."));
    }
}

public sealed record Track(MediaFile File, int Index, bool Video, string Codec, double Duration, long Bitrate,
    int Width, int Height, double Fps, int SampleRate, int Channels, string Language, string Label, bool Default,
    string SampleFormat = "", int Bits = 0, string ChannelLayout = "")
{
    public string CodecName => Codec switch
    {
        "h264" => "H.264",
        "hevc" => "HEVC",
        _ => Codec.ToUpperInvariant()
    };
    public string Display
    {
        get
        {
            string rate = Bitrate > 0 ? $"  ·  {Math.Round(Bitrate / 1000d)} kbps" : "";
            string language = Language is "" or "und" ? "" : $"  ·  {Language}";
            string label = string.IsNullOrWhiteSpace(Label) ? "" : $"  ·  {Label}";
            return Video ? $"{Width} × {Height}  ·  {CodecName}  ·  {Fps:0.##} fps{rate}"
                : $"{CodecName}  ·  {SampleRate / 1000d:0.##} kHz  ·  {Channels} {MediaText.Pick("声道", Channels == 1 ? "channel" : "channels")}{rate}{language}{label}";
        }
    }
}

public sealed record Probe(string Title, IReadOnlyList<Track> Tracks)
{
    public string Container { get; init; } = "";
}
public sealed record MediaItem(string Key, string Title, string Source, bool IsCache, IReadOnlyList<Track> Videos,
    IReadOnlyList<Track> Audios, string? Cover = null)
{
    public string BvId { get; init; } = "";
    public string Uploader { get; init; } = "";
    public string Part { get; init; } = "";
    public string PartTitle { get; init; } = "";
    public double Duration => Math.Max(Videos.FirstOrDefault()?.Duration ?? 0, Audios.FirstOrDefault()?.Duration ?? 0);
    public long Size => Videos.Concat(Audios).Select(t => t.File).Distinct().Sum(f => f.Size);
    public string FileStem => Names.Clean(Title);
}

public sealed record Selection(MediaItem Item, int VideoIndex = 0, int AudioIndex = 0, string? Title = null)
{
    public Track? Video => Item.Videos.ElementAtOrDefault(VideoIndex);
    public Track? Audio => Item.Audios.ElementAtOrDefault(AudioIndex);
    public string Name => string.IsNullOrWhiteSpace(Title) ? Item.Title : Names.Title(Title);
}
public sealed record ExportProgress(double Fraction, string Stage);
public sealed record ScanIssue(string Path, string Description);
public sealed record ScanResult(List<MediaItem> Items, List<ScanIssue> Issues);

public static class Names
{
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "AUX","CON","PRN","NUL","CONIN$","CONOUT$","COM¹","COM²","COM³","LPT¹","LPT²","LPT³",
        "COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9",
        "LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"
    };
    public static string Title(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var b = new StringBuilder();
        foreach (char c in value)
        {
            if (c is '\u202a' or '\u202b' or '\u202c' or '\u202d' or '\u202e' or '\u2066' or '\u2067' or '\u2068' or '\u2069') continue;
            b.Append(char.IsControl(c) ? ' ' : c);
        }
        return Shorten(b.ToString().Trim(), 512);
    }
    public static string Shorten(string text, int limit)
    {
        if (text.Length <= limit) return text;
        int last = 0;
        foreach (int index in StringInfo.ParseCombiningCharacters(text))
        {
            if (index > limit) break;
            last = index;
        }
        return text[..last].TrimEnd(' ', '.');
    }
    public static string Clean(string? value, int limit = 200)
    {
        string name = Title(value).Replace(':', '：').Replace('/', '／').Replace('\\', '＼')
            .Replace('|', '｜').Replace('?', '？').Replace('*', '＊').Replace('"', '＂')
            .Replace('<', '＜').Replace('>', '＞').TrimEnd('.', ' ');
        name = Shorten(name, limit);
        if (string.IsNullOrWhiteSpace(name)) return "未命名";
        return Reserved.Contains(name.Split('.')[0].TrimEnd()) ? "_" + name : name;
    }
    public static string ExportStem(string title, string directory) =>
        Clean(title, Math.Clamp(240 - Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).Length - 12, 16, 200));

    public static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Round(Math.Max(0, seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }
    public static string Bytes(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1048576 => $"{bytes / 1024d:0.##} KB",
        < 1073741824 => $"{bytes / 1048576d:0.##} MB",
        _ => $"{bytes / 1073741824d:0.##} GB"
    };
}
