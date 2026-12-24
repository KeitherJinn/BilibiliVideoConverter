using System.Text.Json;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter.Core;

public sealed record OutputProof(ExportedFile File, MediaFile Snapshot, bool Video, bool UsedHistory);
public sealed record DuplicateReview(IReadOnlyList<OutputProof> Confirmed, OutputKind? Missing,
    IReadOnlyList<string> Warnings)
{
    public bool Complete => Missing == null;
    public bool Partial => !Complete && Confirmed.Count > 0;
    public void CheckUnchanged()
    {
        foreach (var proof in Confirmed)
        {
            proof.Snapshot.CheckUnchanged();
            foreach (var track in proof.File.Tracks) track.Track.Source.File.CheckUnchanged();
        }
    }
}

public sealed record SessionResult(ExportResult Report, int Created, DuplicateReview? Review);

// One sequential batch, one fresh directory listing. No digest cache survives the operation.
public sealed class ExportSession
{
    private sealed class Phase(IProgress<ExportProgress> total, double start, double length) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => total.Report(value with { Fraction = start + length * value.Fraction });
    }

    private readonly Engine _engine;
    private readonly Exporter _exporter;
    private readonly HistoryStore? _store;
    private readonly Dictionary<string, Probe?> _media = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(Track Track, string? Pcm, bool Decode), string> _hashes = [];
    private readonly List<HistoryEntry> _history = [];
    private readonly List<ExportMatch> _files = [];
    private ExportIndex? _index;
    public ExportSettings Settings { get; }
    public string? Warning { get; private set; }

    public ExportSession(Engine engine, ExportSettings settings, HistoryStore? store = null)
    {
        settings.Validate();
        _engine = engine;
        _exporter = new(engine);
        _store = store;
        Settings = settings;
    }

    private void History(Action<HistoryStore> operation)
    {
        if (_store == null) return;
        try { operation(_store); }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            // SQLite failures never roll back a successful media commit or authorize skipping a file.
            Warning = Pick("本地历史库不可用，部分记录未能读取或保存。", "History unavailable. Some records could not be loaded or saved.");
        }
    }

    private void ReadFolder(CancellationToken token)
    {
        if (_index != null) return;
        _index = ExportIndex.Read(Settings.Directory, token);
        _files.AddRange(_index.Search("", token));
        History(store => _history.AddRange(store.Read(Settings.Directory, token)));
    }

    private async Task<string> Digest(Track track, string? pcm, CancellationToken token, bool decode = false)
    {
        var key = (track, pcm, decode);
        track.File.CheckUnchanged();
        if (_hashes.TryGetValue(key, out string? digest)) return digest;
        digest = await _engine.HashAsync(track, pcm, decode, token).ConfigureAwait(false);
        track.File.CheckUnchanged();
        _hashes.Add(key, digest);
        return digest;
    }

    private static bool SameEncoding(PlannedTrack plan, ExportSettings old, ExportSettings current) =>
        plan.Source.Video ? old.Encoder == current.Encoder && old.Mp4Mode == current.Mp4Mode &&
                            (current.Mp4Mode == VideoMode.Original || old.VideoValue == current.VideoValue)
        : plan.Codec == "mp3" ? old.Mp3Mode == current.Mp3Mode && old.Mp3Value == current.Mp3Value
        : old.AacKbps == current.AacKbps;

    private IEnumerable<TrackCheck> Encodings(PlannedTrack plan)
    {
        var source = plan.Source;
        return _history.Where(h => h.VerifiedUtc.HasValue && SameEncoding(plan, h.Options, Settings))
            .SelectMany(h => h.File.Tracks)
            .Where(t => t.Track.Method == Transfer.Encode && t.Track.Codec == plan.Codec &&
                t.EncodingInputHash is { Length: 64 } && t.OutputHash is { Length: 64 } &&
                t.Track.Source.Video == source.Video && t.Track.Source.Codec == source.Codec &&
                t.Track.Source.Width == source.Width && t.Track.Source.Height == source.Height &&
                t.Track.Source.SampleRate == source.SampleRate && t.Track.Source.Channels == source.Channels);
    }

    private async Task<OutputProof?> Compare(PlannedFile target, string path, CancellationToken token)
    {
        if (!_media.TryGetValue(path, out var probe))
        {
            _media[path] = null;
            probe = await _engine.ProbeAsync(path, token).ConfigureAwait(false);
            _media[path] = probe;
        }
        if (probe == null || probe.Tracks.Count != target.Tracks.Count) return null;
        string format = target.Muxer switch
        {
            "ipod" or "mp4" => "mp4",
            "opus" => "ogg",
            _ => target.Muxer
        };
        if (!probe.Container.Split(',').Contains(format, StringComparer.OrdinalIgnoreCase)) return null;
        var snapshot = probe.Tracks[0].File;
        snapshot.CheckUnchanged();
        // External muxers may put the soundtrack before the video. Preserve real stream indexes in the report.
        var actual = probe.Tracks.OrderByDescending(t => t.Video).ThenBy(t => t.Index).ToArray();
        for (int i = 0; i < actual.Length; i++)
        {
            var planned = target.Tracks[i];
            Verification.Validate(planned, actual[i], Settings);
            if (planned.Source.Video && (actual[i].Width != planned.Source.Width || actual[i].Height != planned.Source.Height))
                return null;
            if (planned.Source.Duration <= 0 || actual[i].Duration <= 0 ||
                Math.Abs(planned.Source.Duration - actual[i].Duration) > Math.Max(.5, planned.Source.Duration * .002)) return null;
        }

        var checks = new List<TrackCheck>();
        for (int i = 0; i < actual.Length; i++)
        {
            var planned = target.Tracks[i];
            var stream = actual[i];
            string source = await Digest(planned.Source, planned.PcmCodec, token).ConfigureAwait(false);
            string output = await Digest(stream, planned.PcmCodec, token, planned.Method == Transfer.Encode).ConfigureAwait(false);
            if (planned.Method == Transfer.Encode)
            {
                // A past encode is reusable only when both independent fingerprints and
                // the requested codec settings match a saved, verified encoding operation.
                bool known = Encodings(planned).Any(t => t.EncodingInputHash == source && t.OutputHash == output);
                if (!known) return null;
                checks.Add(new(planned, stream.Index, null, output) { EncodingInputHash = source });
            }
            else
            {
                if (source != output) return null;
                checks.Add(new(planned, stream.Index, source, output));
            }
        }
        snapshot.CheckUnchanged();
        return new(new(path, checks), snapshot, actual.Any(t => t.Video), checks.Any(t => t.EncodingInputHash != null));
    }

    public async Task<DuplicateReview> InspectAsync(Selection selection, CancellationToken token = default,
        IProgress<ExportProgress>? progress = null)
    {
        token.ThrowIfCancellationRequested();
        var plan = ExportPlan.Create(selection, Settings);
        if (plan.Problem != null) throw new InvalidDataException(plan.Problem);
        foreach (var file in plan.Files.SelectMany(f => f.Tracks).Select(t => t.Source.File).Distinct())
            file.CheckUnchanged();
        ReadFolder(token);
        var sources = selection.Item.Videos.Concat(selection.Item.Audios).Select(t => t.File.Path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var byName = _index!.Match(selection.Name, selection.Item.Title, token)
            .Concat(_index.Match(FileNaming.Render(selection, Settings.NameTemplate), token: token))
            .Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var confirmed = new List<OutputProof>();
        var warnings = new List<string>();
        bool video = Settings.WantsVideo, audio = Settings.WantsAudio;
        for (int part = 0; part < plan.Files.Count; part++)
        {
            token.ThrowIfCancellationRequested();
            var target = plan.Files[part];
            var candidates = _files.Where(f => !sources.Contains(f.Path) &&
                Path.GetExtension(f.Path).Equals(target.Extension, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => byName.Contains(f.Path)).ToArray();
            if (candidates.Length == 0) continue;
            // An encode can only match a verified source-to-output association. Avoid
            // probing a whole folder of unrelated MP3s when we know no such link exists.
            bool supported = true;
            foreach (var track in target.Tracks.Where(t => t.Method == Transfer.Encode))
            {
                var known = Encodings(track).ToArray();
                if (known.Length > 0)
                {
                    string hash = await Digest(track.Source, null, token).ConfigureAwait(false);
                    if (known.Any(t => t.EncodingInputHash == hash)) continue;
                }
                supported = false;
                if (candidates.Any(c => byName.Contains(c.Path)))
                    warnings.Add(target.Extension + Pick(" · 缺少源轨道与本次编码参数对应的校验记录",
                        " · No verified history for these tracks and encoding settings"));
                break;
            }
            if (!supported) continue;
            long lastProgress = 0;
            for (int n = 0; n < candidates.Length; n++)
            {
                token.ThrowIfCancellationRequested();
                string path = candidates[n].Path;
                if (progress != null && (n == 0 || Environment.TickCount64 - lastProgress >= 80))
                {
                    lastProgress = Environment.TickCount64;
                    progress.Report(new((part + (double)n / candidates.Length) / plan.Files.Count,
                        Pick($"候选文件 {n + 1}/{candidates.Length}", $"Candidate {n + 1}/{candidates.Length}")));
                }
                try
                {
                    var match = await Compare(target, path, token).ConfigureAwait(false);
                    if (match != null)
                    {
                        confirmed.Add(match);
                        if (match.Video) video = false; else audio = false;
                        break;
                    }
                    if (byName.Contains(path)) warnings.Add(Path.GetFileName(path) +
                        Pick(" · 规格、哈希或转码历史不匹配", " · Different properties, hash or encoding history"));
                }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
                {
                    if (byName.Contains(path)) warnings.Add(Path.GetFileName(path) +
                        Pick(" · 文件不可读或轨道不符合要求", " · Unreadable file or incompatible tracks"));
                }
            }
        }
        token.ThrowIfCancellationRequested();
        foreach (var t in plan.Files.SelectMany(f => f.Tracks)) t.Source.File.CheckUnchanged();
        OutputKind? missing = video && audio ? OutputKind.Both : video ? OutputKind.Video : audio ? OutputKind.Audio : null;
        var result = new DuplicateReview(confirmed, missing, warnings);
        result.CheckUnchanged();
        return result;
    }

    public async Task<SessionResult> RunAsync(Selection selection, CancellationToken token = default,
        IProgress<ExportProgress>? progress = null)
    {
        token.ThrowIfCancellationRequested();
        var preflight = progress == null ? null : new Phase(progress, 0, 0.3);
        var review = Settings.FillMissing ? await InspectAsync(selection, token, preflight).ConfigureAwait(false) : null;
        token.ThrowIfCancellationRequested();
        review?.CheckUnchanged();
        var existing = review?.Confirmed.Select(f => f.File).ToArray() ?? [];
        var files = new List<ExportedFile>(existing);
        var options = review?.Missing is { } kind ? Settings with { Kind = kind } : Settings;
        string note = "";
        if (review?.Complete != true)
        {
            var writing = review != null && progress != null ? new Phase(progress, 0.3, 0.7) : progress;
            var output = await _exporter.ExportAsync(selection, options, token, writing).ConfigureAwait(false);
            note = output.Note;
            files.AddRange(output.Files);
            History(store => _history.AddRange(store.Save(selection, options, output)));
            if (_index != null)
            {
                foreach (var file in output.Files)
                {
                    var info = new FileInfo(file.Path);
                    _files.Add(new(file.Path, file.Tracks.Any(t => t.Track.Source.Video), info.Length, info.LastWriteTimeUtc, MatchKind.Exact));
                }
            }
        }
        review?.CheckUnchanged();
        foreach (var proof in review?.Confirmed ?? [])
        {
            var file = proof.File;
            if (_history.Any(h => h.VerifiedUtc.HasValue && h.File.Path.Equals(file.Path, StringComparison.OrdinalIgnoreCase)
                && h.SourceKey == selection.Item.Key && h.Unchanged() &&
                h.File.Tracks.Select(t => t.OutputHash).SequenceEqual(file.Tracks.Select(t => t.OutputHash)))) continue;
            var settings = Settings with { Kind = proof.Video ? OutputKind.Video : OutputKind.Audio };
            History(store => _history.AddRange(store.Save(selection, settings, new([file], "", Settings.StrictLossless), true)));
        }
        if (review?.Complete == true) progress?.Report(new(1, Pick("已核验并复用", "Verified and reused")));
        if (existing.Length > 0)
            note = (Pick($"复用已核验成品 {existing.Length} 个", $"Reused {existing.Length} verified file(s)") + "  " + note).Trim();
        return new(new(files.OrderByDescending(f => f.Tracks.Any(t => t.Track.Source.Video)).ToArray(),
            note, Settings.StrictLossless), files.Count - existing.Length, review);
    }
}
