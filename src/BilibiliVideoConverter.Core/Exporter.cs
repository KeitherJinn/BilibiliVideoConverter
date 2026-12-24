using System.Collections.Concurrent;
using System.Globalization;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter.Core;

public sealed class Exporter(Engine engine)
{
    private readonly ConcurrentDictionary<VideoEncoder, byte> _available = new();
    public static string? Problem(Selection selection, ExportSettings options) => ExportPlan.Create(selection, options).Problem;
    public static string Note(Selection selection, ExportSettings options) => ExportPlan.Create(selection, options).Note;

    public static (string? Video, string? Audio) Extensions(Selection selection, ExportSettings options)
    {
        var files = ExportPlan.Create(selection, options).Files;
        return (files.FirstOrDefault(f => f.Tracks.Any(t => t.Source.Video))?.Extension,
            files.FirstOrDefault(f => f.Tracks.All(t => !t.Source.Video))?.Extension);
    }

    public static (string? Problem, string Note, string Formats) Preview(Selection selection, ExportSettings options)
    {
        var plan = ExportPlan.Create(selection, options);
        return (plan.Problem, plan.Note, string.Join(" + ", plan.Files.Select(f => f.Extension[1..].ToUpperInvariant())));
    }

    public async Task<ExportResult> ExportAsync(Selection selection, ExportSettings options,
        CancellationToken token = default, IProgress<ExportProgress>? progress = null)
    {
        options.Validate();
        token.ThrowIfCancellationRequested();
        var plan = ExportPlan.Create(selection, options);
        if (plan.Problem is { } problem) throw new InvalidDataException(problem);
        var tracks = plan.Files.SelectMany(f => f.Tracks).ToList();
        // Fail closed even if a future format adds a new path through the planner.
        if (options.StrictLossless && tracks.Any(t => t.Method != Transfer.Copy))
            throw new InvalidDataException(Pick("严格无损模式禁止转码。", "Strict lossless forbids transcoding."));
        var inputs = tracks.Select(t => t.Source.File).Distinct().ToList();
        foreach (var file in inputs) file.CheckUnchanged();
        string name = FileNaming.Render(selection, options.NameTemplate);
        if (options.Encoder != VideoEncoder.Software && tracks.Any(t => t.Source.Video && t.Method == Transfer.Encode)
            && !_available.ContainsKey(options.Encoder))
        {
            if (!await VideoEncoding.AvailableAsync(engine, options.Encoder, token).ConfigureAwait(false))
                throw new InvalidDataException(VideoEncoding.Unavailable(options.Encoder));
            _available.TryAdd(options.Encoder, 0);
        }
        string output = Directory.CreateDirectory(options.Directory).FullName;
        string scratch = Path.Combine(output, ".bvc-" + Guid.NewGuid().ToString("N"));
        var args = new List<string>();
        foreach (var file in inputs) Engine.AddInput(args, file);
        var staged = new List<ExportedFile>();
        foreach (var file in plan.Files)
        {
            string path = Path.Combine(scratch, "export" + file.Extension);
            foreach (var track in file.Tracks)
                args.AddRange(["-map", $"{inputs.IndexOf(track.Source.File)}:{track.Source.Index}"]);
            args.AddRange(["-map_metadata", "-1", "-map_chapters", "-1", "-metadata", "title=" + selection.Name]);
            foreach (var track in file.Tracks) AddCodec(args, track, file, options);
            if (file.Muxer is "mp4" or "ipod") args.AddRange(["-movflags", "+faststart"]);
            if (file.Muxer == "wav") args.AddRange(["-rf64", "auto"]);
            if (file.Muxer == "mp3") args.AddRange(["-id3v2_version", "3", "-write_xing", "1"]);
            args.AddRange(["-f", file.Muxer, path]);
            staged.Add(new(path, file.Tracks.Select((t, index) => new TrackCheck(t, index)).ToArray()));
        }

        double duration = tracks.Max(t => t.Source.Duration);
        string formats = string.Join(Pick(" 和 ", " and "), plan.Files.Select(f => f.Extension[1..].ToUpperInvariant()));
        string stage = tracks.All(t => t.Method == Transfer.Copy) ? Pick("直接封装 ", "Muxing ") + formats
            : Pick("导出 ", "Exporting ") + formats;
        progress?.Report(new(0, stage));
        Directory.CreateDirectory(scratch);
        try
        {
            await engine.EncodeAsync(args, line =>
            {
                const string prefix = "out_time_us=";
                if (line.StartsWith(prefix, StringComparison.Ordinal) && duration > 0 &&
                    long.TryParse(line.AsSpan(prefix.Length), out var us))
                    progress?.Report(new(Math.Clamp(us / 1_000_000d / duration, 0, 1) * (options.CheckHashes ? 0.74 : 0.96), stage));
            }, token).ConfigureAwait(false);
            foreach (var file in inputs) file.CheckUnchanged();
            progress?.Report(new(options.CheckHashes ? 0.75 : 0.97, Pick("校验轨道与时长", "Checking tracks and duration")));
            var stagedResult = new ExportResult(staged, plan.Note, options.StrictLossless);
            var verified = await new Verification(engine).CheckAsync(stagedResult, options.CheckHashes, token, progress, options)
                .ConfigureAwait(false);
            foreach (var file in inputs) file.CheckUnchanged();
            token.ThrowIfCancellationRequested();
            var result = Commit(output, name, verified);
            progress?.Report(new(1, Pick("完成", "Done")));
            return result;
        }
        finally
        {
            foreach (var file in staged)
                try { File.Delete(file.Path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            try { Directory.Delete(scratch); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    public Task<ExportResult> RecheckAsync(ExportResult result, CancellationToken token = default,
        IProgress<ExportProgress>? progress = null) => new Verification(engine).CheckAsync(result, true, token, progress);

    private static void AddCodec(List<string> args, PlannedTrack track, PlannedFile file, ExportSettings options)
    {
        var source = track.Source;
        if (track.Method == Transfer.Copy)
        {
            args.AddRange([source.Video ? "-c:v" : "-c:a", "copy"]);
            if (file.Muxer == "mp4" && source.Codec == "hevc") args.AddRange(["-tag:v", "hvc1"]);
            return;
        }
        if (track.Method == Transfer.Pcm)
        {
            args.AddRange(["-c:a", track.Codec]);
            if (track.Codec is "flac" or "alac")
            {
                string format = track.PcmCodec == "pcm_s16le" ? "s16" : "s32";
                args.AddRange(["-sample_fmt", track.Codec == "alac" ? format + "p" : format]);
            }
            return;
        }
        switch (track.Codec)
        {
            case "h264":
                VideoEncoding.Append(args, options);
                break;
            case "aac":
                int kbps = options.AacKbps != 0 ? options.AacKbps : source.Channels switch { 1 => 160, 2 => 320, _ => 512 };
                args.AddRange(["-c:a", "aac", "-b:a", Math.Min(kbps, ExportSettings.MaxAac(source)) + "k"]);
                break;
            case "mp3":
                args.AddRange(["-c:a", "libmp3lame", "-compression_level", "0",
                    "-ar", options.SampleRate(source.SampleRate).ToString(CultureInfo.InvariantCulture), "-ac", source.Channels == 1 ? "1" : "2"]);
                if (options.Mp3Mode == AudioMode.Vbr) args.AddRange(["-q:a", options.Mp3Value.ToString(CultureInfo.InvariantCulture)]);
                else
                {
                    if (options.Mp3Mode == AudioMode.Abr) args.AddRange(["-abr", "1"]);
                    args.AddRange(["-b:a", options.Mp3Value + "k"]);
                }
                break;
            default:
                throw new InvalidOperationException(Pick("未知的编码选项。", "Unknown encoder option."));
        }
    }

    private static ExportResult Commit(string output, string name, ExportResult result)
    {
        string stem = Names.ExportStem(name, output);
        for (int i = 1; i <= 10000; i++)
        {
            string path = Path.Combine(output, stem + (i == 1 ? "" : $" ({i})"));
            var final = result.Files.Select(file => file with { Path = path + Path.GetExtension(file.Path) }).ToArray();
            if (final.Any(f => Path.Exists(f.Path))) continue;
            int moved = 0;
            try
            {
                for (; moved < final.Length; moved++) File.Move(result.Files[moved].Path, final[moved].Path);
                return result with { Files = final };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A different writer may have claimed the second name during the first move.
                bool collision = ex is IOException && Path.Exists(final[moved].Path);
                for (int j = moved - 1; j >= 0; j--) File.Move(final[j].Path, result.Files[j].Path);
                if (!collision) throw;
            }
        }
        throw new IOException(Pick("同名文件过多，请换一个名称。", "Too many files share this name. Choose another name."));
    }
}
