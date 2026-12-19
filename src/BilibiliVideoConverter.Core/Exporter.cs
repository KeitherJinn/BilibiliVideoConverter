using System.Globalization;

namespace BilibiliVideoConverter.Core;

public sealed class Exporter(Engine engine)
{
    private static bool CanCopyVideo(string codec) => codec is "h264" or "hevc" or "av1" or "mpeg4" or "vp9" or "mpeg2video";
    private static bool CanCopyAudio(string codec) => codec is "aac" or "mp3" or "alac" or "opus" or "flac" or "ac3" or "eac3";

    public static string? Problem(Selection selection, ExportSettings options)
    {
        if (options.WantsMp4 && selection.Video == null) return "缺少视频轨，请选择仅导出 MP3。";
        if (options.WantsMp3 && selection.Audio == null) return "缺少音轨，无法生成 MP3。";
        if (options.WantsMp4 && selection.Video is { } v && selection.Audio is { } a &&
            v.File != a.File && v.Duration > 0 && a.Duration > 0 &&
            Math.Abs(v.Duration - a.Duration) > Math.Max(4, Math.Max(v.Duration, a.Duration) * 0.04))
            return "分离的音视频时长相差过大，请检查配对或切换轨道。";
        return null;
    }

    public static string Note(Selection selection, ExportSettings options)
    {
        var notes = new List<string>();
        if (options.WantsMp4 && selection.Video is { } v)
        {
            if (options.Mp4Mode == VideoMode.Original && !CanCopyVideo(v.Codec)) notes.Add($"{v.CodecName} 将转为 H.264");
            if (selection.Audio is null) notes.Add("无声视频");
            else if (options.AacKbps == 0 && !CanCopyAudio(selection.Audio.Codec)) notes.Add($"{selection.Audio.CodecName} 将转为 AAC");
            else if (options.AacKbps > ExportSettings.MaxAac(selection.Audio))
                notes.Add($"此音轨的 AAC 目标将限制为 {ExportSettings.MaxAac(selection.Audio)} kbps");
        }
        if (options.WantsMp3 && selection.Audio is { } audio)
        {
            if (audio.Channels > 2) notes.Add("MP3 混为双声道");
            int rate = options.SampleRate(audio.SampleRate);
            if (rate != audio.SampleRate) notes.Add($"MP3 使用 {rate / 1000d:0.###} kHz");
        }
        return string.Join(" · ", notes);
    }

    public async Task<ExportResult> ExportAsync(Selection selection, ExportSettings options,
        CancellationToken token = default, IProgress<ExportProgress>? progress = null)
    {
        options.Validate();
        token.ThrowIfCancellationRequested();
        if (Problem(selection, options) is { } problem) throw new InvalidDataException(problem);
        Track? v = options.WantsMp4 ? selection.Video : null;
        Track? a = selection.Audio;
        var files = new[] { v?.File, a?.File }.OfType<MediaFile>().Distinct().ToList();
        foreach (var file in files) file.CheckUnchanged();
        var output = Directory.CreateDirectory(options.Directory).FullName;
        var scratch = Path.Combine(output, ".bvc-" + Guid.NewGuid().ToString("N"));
        string mp4 = Path.Combine(scratch, "video.mp4");
        string mp3 = Path.Combine(scratch, "audio.mp3");
        var args = new List<string>();
        foreach (var file in files) Engine.AddInput(args, file);
        void Map(Track t) => args.AddRange(["-map", $"{files.IndexOf(t.File)}:{t.Index}"]);
        void Metadata() => args.AddRange(["-map_metadata", "-1", "-map_chapters", "-1", "-metadata", "title=" + selection.Name]);
        bool copyVideo = v != null && options.Mp4Mode == VideoMode.Original && CanCopyVideo(v.Codec);
        bool copyAudio = a != null && options.AacKbps == 0 && CanCopyAudio(a.Codec);
        if (v != null)
        {
            Map(v);
            if (a != null) Map(a);
            Metadata();
            if (copyVideo)
            {
                args.AddRange(["-c:v", "copy"]);
                if (v.Codec == "hevc") args.AddRange(["-tag:v", "hvc1"]);
            }
            else
            {
                args.AddRange(["-c:v", "libx264", "-preset", "medium", "-threads:v", "0", "-fps_mode:v", "passthrough"]);
                if (options.Mp4Mode == VideoMode.Bitrate)
                    args.AddRange(["-b:v", options.VideoValue + "k"]);
                else args.AddRange(["-crf", options.Mp4Mode == VideoMode.Quality ? options.VideoValue.ToString(CultureInfo.InvariantCulture) : "18"]);
            }
            if (a != null)
            {
                if (copyAudio) args.AddRange(["-c:a", "copy"]);
                else
                {
                    int kbps = options.AacKbps != 0 ? options.AacKbps : a.Channels switch { 1 => 160, 2 => 320, _ => 512 };
                    kbps = Math.Min(kbps, ExportSettings.MaxAac(a));
                    args.AddRange(["-c:a", "aac", "-b:a", kbps + "k"]);
                }
            }
            args.AddRange(["-movflags", "+faststart", "-f", "mp4", mp4]);
        }
        if (options.WantsMp3 && a != null)
        {
            Map(a);
            Metadata();
            args.AddRange(["-vn","-c:a","libmp3lame","-compression_level","0","-id3v2_version","3","-write_xing","1",
                "-ar",options.SampleRate(a.SampleRate).ToString(CultureInfo.InvariantCulture),"-ac",a.Channels == 1 ? "1" : "2"]);
            if (options.Mp3Mode == AudioMode.Vbr)
                args.AddRange(["-q:a", options.Mp3Value.ToString(CultureInfo.InvariantCulture)]);
            else
            {
                if (options.Mp3Mode == AudioMode.Abr) args.AddRange(["-abr", "1"]);
                args.AddRange(["-b:a", options.Mp3Value + "k"]);
            }
            args.AddRange(["-f", "mp3", mp3]);
        }
        double duration = Math.Max(v?.Duration ?? 0, a?.Duration ?? 0);
        string stage = options.Kind switch { OutputKind.Both => "导出 MP4 和 MP3", OutputKind.Mp3 => "编码 MP3", _ => copyVideo ? "封装 MP4" : "编码 MP4" };
        progress?.Report(new(0, stage));
        Directory.CreateDirectory(scratch);
        try
        {
            await engine.EncodeAsync(args, line =>
            {
                const string prefix = "out_time_us=";
                if (line.StartsWith(prefix, StringComparison.Ordinal) && duration > 0 &&
                    long.TryParse(line.AsSpan(prefix.Length), out long us))
                    progress?.Report(new(Math.Clamp(us / 1_000_000d / duration, 0, 1) * 0.96, stage));
            }, token).ConfigureAwait(false);
            foreach (var file in files) file.CheckUnchanged();
            progress?.Report(new(0.97, "校验轨道与时长"));
            if (v != null)
            {
                var media = await engine.ProbeAsync(mp4, token).ConfigureAwait(false);
                ValidateTrack(media, v, copyVideo ? v.Codec : "h264");
                if (a != null) ValidateTrack(media, a, copyAudio ? a.Codec : "aac");
            }
            if (options.WantsMp3 && a != null)
            {
                var audio = await engine.ProbeAsync(mp3, token).ConfigureAwait(false);
                var encoded = ValidateTrack(audio, a, "mp3");
                if (options.Mp3Mode == AudioMode.Cbr && Math.Abs(encoded.Bitrate - options.Mp3Value * 1000L) > 1000)
                    throw new InvalidDataException($"MP3 码率未达到所选规格，实际为 {encoded.Bitrate / 1000} kbps。");
            }
            token.ThrowIfCancellationRequested();
            var result = Commit(output, selection.Name, v != null ? mp4 : null, options.WantsMp3 ? mp3 : null, Note(selection, options));
            progress?.Report(new(1, "完成"));
            return result;
        }
        finally
        {
            TryDelete(mp4); TryDelete(mp3);
            try { Directory.Delete(scratch); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static Track ValidateTrack(Probe media, Track source, string codec)
    {
        var actual = media.Tracks.FirstOrDefault(t => t.Video == source.Video);
        if (actual == null || actual.Codec != codec)
            throw new InvalidDataException($"校验失败，输出中缺少预期的 {codec.ToUpperInvariant()} 轨道。");
        if (source.Video && (actual.Width != source.Width || actual.Height != source.Height) &&
            (actual.Height != source.Width || actual.Width != source.Height))
            throw new InvalidDataException("校验失败，画面尺寸发生变化。");
        if (source.Duration > 0 && Math.Abs(actual.Duration - source.Duration) > Math.Max(1.5, source.Duration * 0.01))
            throw new InvalidDataException($"校验失败，输出时长与源轨道不符（{actual.Duration:0.##} / {source.Duration:0.##} 秒）。");
        return actual;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static ExportResult Commit(string output, string name, string? mp4, string? mp3, string note)
    {
        var stem = Names.Clean(name, Math.Clamp(240 - output.Length - 12, 16, 200));
        for (int i = 1; i <= 10000; i++)
        {
            string path = Path.Combine(output, stem + (i == 1 ? "" : $" ({i})"));
            string? movie = mp4 != null ? path + ".mp4" : null;
            string? audio = mp3 != null ? path + ".mp3" : null;
            if (Path.Exists(movie) || Path.Exists(audio)) continue;
            bool moved = false;
            try
            {
                if (mp4 != null) { File.Move(mp4, movie!); moved = true; }
                if (mp3 != null) File.Move(mp3, audio!);
                return new ExportResult(movie, audio, note);
            }
            catch (IOException) when ((!moved && Path.Exists(movie)) || Path.Exists(audio))
            {
                // Another export won this name. Never overwrite the other writer's file.
                if (moved) File.Move(movie!, mp4!);
            }
            catch
            {
                if (moved) File.Move(movie!, mp4!);
                throw;
            }
        }
        throw new IOException("输出目录中同名文件过多，请换一个名称。");
    }
}
