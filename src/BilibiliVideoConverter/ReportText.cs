using System.IO;
using System.Text;
using BilibiliVideoConverter.Core;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter;

internal sealed record ReportFile(string Path, string Name, IReadOnlyList<ReportTrack> Tracks);
internal sealed record ReportTrack(string SourcePath, string Heading, string Method, string Status, string? Reference, string? Output, bool Matched);

internal static class ReportText
{
    public static IEnumerable<ReportFile> Sections(ExportResult report) => report.Files.Select(file =>
        new ReportFile(file.Path, Path.GetFileName(file.Path), file.Tracks.Select(TrackInfo).ToArray()));

    public static string Summary(ExportResult report)
    {
        var tracks = report.Files.SelectMany(f => f.Tracks).ToList();
        if (!report.Verified) return Pick("未计算哈希。点击「校验成品」开始比对。", "No hashes yet. Select Check files to verify.");
        var parts = new List<string>();
        if (report.StrictLossless) parts.Add(Pick("严格无损", "Strict lossless"));
        int copies = tracks.Count(t => t.Track.Method == Transfer.Copy);
        int pcm = tracks.Count(t => t.Track.Method == Transfer.Pcm);
        int encoded = tracks.Count - copies - pcm;
        if (copies > 0) parts.Add(Pick($"{copies} 条原始码流一致", copies == 1 ? "1 stream hash matched" : $"{copies} stream hashes matched"));
        if (pcm > 0) parts.Add(Pick($"{pcm} 条目标 PCM 一致", pcm == 1 ? "1 target PCM hash matched" : $"{pcm} target PCM hashes matched"));
        if (encoded > 0) parts.Add(Pick($"{encoded} 条转码通过解码检查", encoded == 1 ? "1 track decoded" : $"{encoded} tracks decoded"));
        return string.Join("   ·   ", parts);
    }

    private static ReportTrack TrackInfo(TrackCheck check)
    {
        var plan = check.Track;
        var source = plan.Source;
        string type = source.Video ? Pick("视频", "Video") : Pick("音频", "Audio");
        string heading = $"{type}    {source.CodecName}";
        if (plan.Method != Transfer.Copy) heading += $" → {plan.Codec.ToUpperInvariant()}";
        heading += $"    {Pick("源", "Source")} #{source.Index} → {Pick("输出", "Output")} #{check.OutputIndex}";
        string method = plan.Method switch
        {
            Transfer.Copy => Pick("直接复制 · 编码数据 SHA-256", "Stream copy · Encoded data SHA-256"),
            Transfer.Pcm => Pick("转码 · 目标精度采样 SHA-256", "Converted · Target PCM SHA-256") + $" ({plan.PcmCodec})",
            _ => Pick("转码 · 成品 SHA-256，不与源数据比对", "Encoded · Output SHA-256. No source comparison.")
        };
        string status = check.OutputHash == null ? Pick("未校验", "Unchecked")
            : check.SourceHash == null ? Pick("解码通过", "Decoded")
            : Pick("一致", "Matched");
        return new(source.File.Path, heading, method, status, check.SourceHash, check.OutputHash, check.SourceHash != null);
    }

    public static string Format(ExportResult result, bool includePaths = false)
    {
        var text = new StringBuilder(Summary(result));
        foreach (var file in Sections(result))
        {
            text.AppendLine().AppendLine().AppendLine(includePaths ? file.Path : file.Name);
            foreach (var track in file.Tracks)
            {
                text.AppendLine($"{track.Heading}   ·   {track.Status}");
                text.AppendLine(Pick("源文件  ", "Source  ") + (includePaths ? track.SourcePath : Path.GetFileName(track.SourcePath)));
                text.AppendLine(track.Method);
                if (track.Reference != null) text.AppendLine(Pick("参考值  ", "Reference  ") + track.Reference);
                if (track.Output != null) text.AppendLine(Pick("输出值  ", "Output     ") + track.Output);
            }
        }
        if (result.Note.Length > 0 && (includePaths || result.Note.IndexOfAny(['/', '\\']) < 0)) text.AppendLine(result.Note);
        return text.ToString().TrimEnd();
    }
}
