using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter.Core;

public sealed record TrackCheck(PlannedTrack Track, int OutputIndex, string? SourceHash = null, string? OutputHash = null)
{
    // For encoded tracks this is a separate source fingerprint, never compared to the output bytes.
    public string? EncodingInputHash { get; init; }
}
public sealed record ExportedFile(string Path, IReadOnlyList<TrackCheck> Tracks);

public sealed record ExportResult(IReadOnlyList<ExportedFile> Files, string Note, bool StrictLossless)
{
    public string? Mp4 => Files.FirstOrDefault(f => Path.GetExtension(f.Path) == ".mp4")?.Path;
    public string? Mp3 => Files.FirstOrDefault(f => Path.GetExtension(f.Path) == ".mp3")?.Path;
    public bool Verified => Files.All(f => f.Tracks.All(t => t.OutputHash != null));
    public int TrackCount => Files.Sum(f => f.Tracks.Count);
}

// The report remembers the expected digest. A later recheck can validate the
// saved files without a cache that may have been removed by the Bilibili client.
internal sealed class Verification(Engine engine)
{
    public async Task<ExportResult> CheckAsync(ExportResult result, bool hashes, CancellationToken token,
        IProgress<ExportProgress>? progress, ExportSettings? settings = null)
    {
        var inputs = new Dictionary<(Track Source, string? Pcm), string>();
        var checkedFiles = new List<ExportedFile>();
        double start = settings == null ? 0 : 0.76;
        int current = 0;
        foreach (var file in result.Files)
        {
            token.ThrowIfCancellationRequested();
            var media = await engine.ProbeAsync(file.Path, token).ConfigureAwait(false);
            var checks = new List<TrackCheck>();
            if (media.Tracks.Count != file.Tracks.Count)
                throw new InvalidDataException(Pick("校验失败，输出轨道数量不符。", "Verification failed. Unexpected number of tracks."));
            foreach (var check in file.Tracks)
            {
                var plan = check.Track;
                var actual = media.Tracks.SingleOrDefault(t => t.Index == check.OutputIndex);
                Validate(plan, actual, settings);
                if (!hashes)
                {
                    checks.Add(check);
                    continue;
                }
                current++;
                progress?.Report(new(start + (1 - start) * (current - 1) / result.TrackCount,
                    Pick($"逐轨校验 {current}/{result.TrackCount}", $"Verifying {current}/{result.TrackCount}")));
                string? expected = check.SourceHash;
                if (plan.Method != Transfer.Encode && expected == null)
                {
                    var key = (plan.Source, plan.PcmCodec);
                    if (!inputs.TryGetValue(key, out expected))
                    {
                        plan.Source.File.CheckUnchanged();
                        expected = await engine.HashAsync(plan.Source, plan.PcmCodec, false, token).ConfigureAwait(false);
                        inputs.Add(key, expected);
                    }
                }
                // For lossy conversions, decode the whole stream and fingerprint the
                // encoded output. Comparing its bytes with the source would be meaningless.
                string digest = await engine.HashAsync(actual!, plan.PcmCodec, plan.Method == Transfer.Encode, token).ConfigureAwait(false);
                actual!.File.CheckUnchanged();
                string? reference = check.OutputHash ?? expected;
                if (reference != null && digest != reference)
                {
                    string kind = plan.Source.Video ? Pick("视频", "Video") : Pick("音频", "Audio");
                    string action = settings == null ? Pick("请检查成品是否被替换或修改。", "Check whether the output was replaced or changed.")
                        : Pick("该项未保存。容器也可能改变编码数据的封装方式。", "This item was not saved. The container may have changed packet framing.");
                    throw new InvalidDataException($"{kind} #{check.OutputIndex} · {plan.Codec.ToUpperInvariant()} · SHA-256 " +
                        Pick("不一致", "mismatch") + $"\n{Pick("预期", "Expected")}  {reference}\n{Pick("实际", "Actual")}  {digest}\n{action}");
                }
                string? input = check.EncodingInputHash;
                if (plan.Method == Transfer.Encode && settings != null)
                {
                    var inputKey = (plan.Source, (string?)null);
                    if (!inputs.TryGetValue(inputKey, out input))
                    {
                        plan.Source.File.CheckUnchanged();
                        input = await engine.HashAsync(plan.Source, null, false, token).ConfigureAwait(false);
                        inputs.Add(inputKey, input);
                    }
                }
                checks.Add(check with { SourceHash = expected, OutputHash = digest, EncodingInputHash = input });
            }
            checkedFiles.Add(file with { Tracks = checks });
        }
        foreach (var key in inputs.Keys) key.Source.File.CheckUnchanged();
        token.ThrowIfCancellationRequested();
        return result with { Files = checkedFiles };
    }

    internal static void Validate(PlannedTrack plan, Track? actual, ExportSettings? settings)
    {
        Track source = plan.Source;
        if (actual == null || actual.Video != source.Video || actual.Codec != plan.Codec)
            throw new InvalidDataException(Pick($"校验失败，输出中缺少预期的 {plan.Codec.ToUpperInvariant()} 轨道。",
                $"Verification failed. The expected {plan.Codec.ToUpperInvariant()} track is missing."));
        if (source.Video && (actual.Width != source.Width || actual.Height != source.Height) &&
            (actual.Height != source.Width || actual.Width != source.Height))
            throw new InvalidDataException(Pick("校验失败，画面尺寸发生变化。", "Verification failed. The video dimensions changed."));
        if (!source.Video && plan.Method != Transfer.Encode &&
            (source.SampleRate != actual.SampleRate || source.Channels != actual.Channels))
            throw new InvalidDataException(Pick("校验失败，采样率或声道数发生变化。", "Verification failed. The sample rate or channel count changed."));
        if (!source.Video && plan.Method != Transfer.Encode && source.Channels > 2 &&
            source.ChannelLayout is not ("" or "unknown") && actual.ChannelLayout != source.ChannelLayout)
            throw new InvalidDataException(Pick($"校验失败，无法保持 {source.ChannelLayout} 声道布局。请尝试原始音轨或其他容器。",
                $"Verification failed. Could not preserve the {source.ChannelLayout} channel layout. Try Original audio or another container."));
        if (plan.Method == Transfer.Pcm && plan.Codec is "flac" or "alac" && actual.Bits != (plan.PcmCodec == "pcm_s16le" ? 16 : 24))
            throw new InvalidDataException(Pick("校验失败，音频位深不符。", "Verification failed. Unexpected audio bit depth."));
        if (plan.Method == Transfer.Encode && plan.Codec == "mp3" && settings is { Mp3Mode: AudioMode.Cbr } &&
            Math.Abs(actual.Bitrate - settings.Mp3Value * 1000L) > 1000)
            throw new InvalidDataException(Pick($"MP3 码率未达到所选规格，实际为 {actual.Bitrate / 1000} kbps。",
                $"The MP3 bitrate differs from the selection. Actual bitrate is {actual.Bitrate / 1000} kbps."));
        if (source.Duration > 0 && Math.Abs(actual.Duration - source.Duration) > Math.Max(1.5, source.Duration * 0.01))
            throw new InvalidDataException(Pick($"校验失败，输出时长与源轨道不符（{actual.Duration:0.##} / {source.Duration:0.##} 秒）。",
                $"Verification failed. The output lasts {actual.Duration:0.##} s but the source lasts {source.Duration:0.##} s."));
    }
}
