using BilibiliVideoConverter.Core;

internal static class UpgradeTests
{
    private sealed class ProgressLog : IProgress<ExportProgress>
    {
        public readonly List<double> Values = [];
        public void Report(ExportProgress value) => Values.Add(value.Fraction);
    }

    public static async Task Run(Engine engine, string work, Func<string[], Task<string>> ffmpeg, Action<bool, string> check)
    {
        string Folder(string name) => Directory.CreateDirectory(Path.Combine(work, name)).FullName;
        var cache = Folder("source");
        var output = Folder(Path.Combine("source", "exports"));
        var db = Path.Combine(work, "db", "history.db");
        var store = new HistoryStore(db);
        var scanner = new Scanner(engine);
        var exporter = new Exporter(engine);
        async Task Throws<T>(Func<Task> action, string label) where T : Exception
        {
            try { await action(); }
            catch (T) { check(true, label); return; }
            check(false, label);
        }
        string video = Path.Combine(cache, "123-17-80.m4s");
        string sound = Path.Combine(cache, "123-17-30280.m4s");
        await ffmpeg(["-f", "lavfi", "-i", "color=blue:s=640x360:r=25:d=1.6", "-an", "-c:v", "libx264", "-f", "mp4", video]);
        await ffmpeg(["-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo:d=1.6", "-vn", "-c:a", "aac", "-f", "mp4", sound]);
        File.WriteAllText(Path.Combine(cache, "videoInfo.json"),
            """{"title":"Coast","status":"completed","owner":{"name":"Creator"},"bvid":"BVexample","page_data":{"part":"Evening","page":2}}""");
        var item = (await scanner.ScanAsync([cache])).Items.Single();
        var choice = new Selection(item, Title: "Clip");
        check(item.BvId == "BVexample" && item.Uploader == "Creator" && item.Part == "P2" && item.PartTitle == "Evening", "metadata");
        string template = "{date} {uploader} - {title} [{bv}] {part} {partTitle}";
        check(FileNaming.Render(choice, template, new(2026, 2, 1)) == "2026-02-01 Creator - Clip [BVexample] P2 Evening", "all template fields");
        check(FileNaming.Render(choice with { Title = "{date}" }, "{title}") == "{date}", "no repeated expansion");
        check(FileNaming.Render(choice with { Item = item with { Uploader = "" } }, "[{uploader}]") == "Clip", "empty metadata fallback");
        foreach (var invalid in new[] { "", "literal", "{unknown}", "{title}}", "{{title}", new string('a', 201) + "{bv}" })
            await Throws<ArgumentException>(() => { FileNaming.Validate(invalid); return Task.CompletedTask; }, "invalid template");
        var strict = new ExportSettings(output, Sound: AudioFormat.Original, StrictLossless: true, VerifyHashes: false)
            { FillMissing = true };
        check(!FileNaming.Stem(choice, strict with { NameTemplate = @"..\{title}/:?" }).Any(c => Path.GetInvalidFileNameChars().Contains(c)),
            "templates cannot add path segments");
        var readOnly = await new ExportSession(engine, strict, store).InspectAsync(choice);
        check(readOnly.Missing == OutputKind.Both && !File.Exists(db) && Directory.GetFiles(output).Length == 0, "read only deep check");
        var pair = await new ExportSession(engine, strict, store).RunAsync(choice);
        check(pair.Created == 2 && pair.Report is { TrackCount: 3, Verified: true }, "initial pair");
        check((await scanner.ScanAsync([cache], excludeOutput: output + Path.DirectorySeparatorChar)).Items.Count == 1, "exclude nested output");
        check((await scanner.ScanAsync([cache])).Items.Count == 3, "opt in to scanning the export folder");
        check((await scanner.ScanAsync([output], excludeOutput: output)).Items.Count == 0, "same folder excludes loose outputs");
        check((await scanner.ScanAsync([pair.Report.Mp4!], excludeOutput: output)).Items.Count == 1, "explicit file accepted");
        check(store.ReadHints(output).Count == 2 && store.ReadHints(work).Count == 0, "history hints scoped to the output folder");
        var good = pair.Report.Files[0];
        var missing = pair.Report.Files[1] with { Path = Path.Combine(output, "missing.m4a") };
        await Throws<FileNotFoundException>(() =>
        {
            store.Save(choice, strict, new([good, missing], "", true));
            return Task.CompletedTask;
        }, "failure during a pair transaction");
        check(store.Read().Count == 2, "database transaction rolled back");
        var progress = new ProgressLog();
        var repeated = await new ExportSession(engine, strict, new HistoryStore(db)).RunAsync(choice, progress: progress);
        check(progress.Values.Count > 1 && progress.Values.Last() == 1 && progress.Values.SequenceEqual(progress.Values.Order()),
            "monotonic progress when everything is reused");
        check(repeated.Review!.Complete && repeated.Created == 0 && store.Read().Count == 2, "restart and deduplicate");
        string renamed = Path.Combine(output, "Completely different name.m4a");
        string originalAudio = pair.Report.Files[1].Path;
        File.Move(originalAudio, renamed);
        var renamedResult = await new ExportSession(engine, strict, store).RunAsync(choice);
        check(renamedResult.Created == 0 && renamedResult.Report.Files[1].Path == renamed, "renamed audio verified");
        check(store.Read().Count(r => r.Discovered) == 1 && !store.Read().Single(r => r.File.Path == originalAudio).Unchanged(), "history reflects rename");
        string archive = Folder("archive");
        File.Move(pair.Report.Mp4!, Path.Combine(archive, "video.mp4"));
        var fillVideo = await new ExportSession(engine, strict, store).RunAsync(choice);
        check(fillVideo is { Created: 1, Review.Missing: OutputKind.Video } && File.Exists(renamed), "only missing video");
        File.Move(renamed, Path.Combine(archive, "audio.m4a"));
        var fillAudio = await new ExportSession(engine, strict, store).RunAsync(choice);
        check(fillAudio is { Created: 1, Review.Missing: OutputKind.Audio } && File.Exists(originalAudio), "only missing audio");
        var copy = new ExportSettings(Folder("conflicts"), OutputKind.Video, Sound: AudioFormat.Original, StrictLossless: true) { FillMissing = true };
        string conflict = Path.Combine(copy.Directory, "Clip.mp4");
        await ffmpeg(["-f", "lavfi", "-i", "color=red:s=640x360:r=25:d=1.6", "-i", sound, "-c:v", "libx264", "-c:a", "copy", conflict]);
        var prior = File.ReadAllBytes(conflict);
        var conflictResult = await new ExportSession(engine, copy, store).RunAsync(choice);
        check(conflictResult.Created == 1 && conflictResult.Review!.Warnings.Count > 0 &&
            conflictResult.Report.Mp4!.EndsWith(" (2).mp4") && File.ReadAllBytes(conflict).SequenceEqual(prior), "same name, duration, codec and resolution with wrong video is retained");
        string valid = conflictResult.Report.Mp4!;
        File.Move(valid, Path.Combine(archive, "valid.mp4"));
        File.WriteAllText(valid, "invalid");
        var invalidResult = await new ExportSession(engine, copy, store).InspectAsync(choice);
        check(!invalidResult.Complete && invalidResult.Confirmed.Count == 0, "corrupt output cannot be skipped");
        var mkv = await exporter.ExportAsync(choice, copy with { Container = VideoFormat.Mkv, Directory = archive });
        File.Copy(mkv.Files.Single().Path, Path.Combine(copy.Directory, "Disguised.mp4"));
        check(!(await new ExportSession(engine, copy, store).InspectAsync(choice)).Complete, "wrong container rejected even if the extension matches");
        await ffmpeg(["-i", originalAudio, "-i", video, "-map", "0:a", "-map", "1:v", "-c", "copy", Path.Combine(copy.Directory, "Reordered.mp4")]);
        var reversed = await new ExportSession(engine, copy, store).InspectAsync(choice);
        check(reversed.Complete && reversed.Confirmed.Single().File.Tracks[0].OutputIndex == 1, "allow reversed stream order and keep actual output indexes");
        var reversedReport = await exporter.RecheckAsync(new([reversed.Confirmed.Single().File], "", true));
        check(reversedReport.Verified, "reversed streams can be checked again");
        var selected = new ExportSettings(Folder("same"), OutputKind.Audio, Sound: AudioFormat.Original) { FillMissing = true };
        File.Copy(originalAudio, Path.Combine(selected.Directory, "source.m4a"));
        var standalone = (await scanner.ScanAsync([selected.Directory])).Items.Single();
        check(!(await new ExportSession(engine, selected).InspectAsync(new(standalone))).Complete, "input is not its own output");
        Console.WriteLine("PASS discovery, templates, strict pairs, renamed files, collisions, invalid files and directory exclusions");

        var lossy = new ExportSettings(Folder("mp3"), OutputKind.Audio, Mp3Value: 192) { FillMissing = true };
        var batch = new ExportSession(engine, lossy, store);
        var encoded = await batch.RunAsync(choice);
        check(encoded.Created == 1 && encoded.Report.Files.Single().Tracks.Single() is
            { EncodingInputHash.Length: 64, OutputHash.Length: 64, SourceHash: null }, "separate lossy fingerprints");
        check((await batch.RunAsync(choice)).Created == 0, "verified encode reused in same batch");
        string moved = Path.Combine(lossy.Directory, "Moved.mp3");
        File.Move(encoded.Report.Mp3!, moved);
        var lossReview = await new ExportSession(engine, lossy, new HistoryStore(db)).InspectAsync(choice);
        check(lossReview.Complete && lossReview.Confirmed.Single().UsedHistory, "renamed MP3 with encoding history");
        check(!(await new ExportSession(engine, lossy).InspectAsync(choice)).Complete, "no blind reuse without history");
        check(!(await new ExportSession(engine, lossy with { Mp3Mode = AudioMode.Abr }, store).InspectAsync(choice)).Complete,
            "different bitrate mode invalidates association");
        check(!(await new ExportSession(engine, lossy with { Mp3Value = 320 }, store).InspectAsync(choice)).Complete, "different bitrate");
        var identity = new ExportSettings(Folder("unchecked"), OutputKind.Audio, VerifyHashes: false);
        var uncheckedFile = await new ExportSession(engine, identity, store).RunAsync(choice);
        var uncheckedEntry = store.Read(identity.Directory).Single();
        check(!uncheckedFile.Report.Verified && uncheckedEntry.VerifiedUtc == null, "unchecked stored honestly");
        var later = await exporter.RecheckAsync(uncheckedEntry.Report);
        store.RecordCheck(uncheckedEntry, later.Files.Single());
        check(store.Read(identity.Directory).Single().VerifiedUtc != null && later.Verified, "persistent recheck");
        check(!(await new ExportSession(engine, identity with { FillMissing = true }, store).InspectAsync(choice)).Complete,
            "checking only a lossy output cannot establish its source");
        var newProgress = new ProgressLog();
        var changed = await new ExportSession(engine, lossy with { Mp3Value = 128 }, store).RunAsync(choice, progress: newProgress);
        check(newProgress.Values.Count > 1 && newProgress.Values.Last() == 1 && newProgress.Values.SequenceEqual(newProgress.Values.Order()),
            "monotonic progress for a new encode");
        check(changed.Created == 1 && File.Exists(moved), "keep existing audio for different bitrate");
        File.Copy(changed.Report.Mp3!, moved, true);
        check(!(await new ExportSession(engine, lossy, store).InspectAsync(choice)).Complete, "replaced MP3 rehashed");
        foreach (var type in new[] { AudioFormat.Flac, AudioFormat.Alac, AudioFormat.Wav })
        {
            var pcm = new ExportSettings(Folder(type.ToString()), OutputKind.Audio, Sound: type) { FillMissing = true };
            var first = await new ExportSession(engine, pcm).RunAsync(choice);
            var second = await new ExportSession(engine, pcm).RunAsync(choice);
            check(first.Created == 1 && second.Created == 0 && second.Report.Files.Single().Tracks.Single().Track.Method == Transfer.Pcm,
                "reuse target PCM without history " + type);
        }
        var unavailable = new HistoryStore(Path.Combine(video, "blocked.db"));
        var safe = new ExportSession(engine, strict with { Directory = Folder("offline"), Kind = OutputKind.Audio }, unavailable);
        var saved = await safe.RunAsync(choice);
        check(saved.Created == 1 && File.Exists(saved.Report.Files[0].Path) && safe.Warning != null, "media survives failed history write");
        var broken = Path.Combine(work, "invalid.db");
        File.WriteAllText(broken, "invalid");
        var guarded = new ExportSession(engine, identity with { FillMissing = true }, new HistoryStore(broken));
        check(!(await guarded.InspectAsync(choice)).Complete && guarded.Warning != null, "invalid history cannot bypass checks");
        var cancel = new CancellationToken(true);
        await Throws<OperationCanceledException>(() => new ExportSession(engine, strict, store).RunAsync(choice, cancel), "cancel before inspection");
        var original = store.Read();
        store.Forget(uncheckedEntry.Id);
        check(store.Read().Count == original.Count - 1 && File.Exists(uncheckedEntry.File.Path), "forget one retains media");
        store.Forget(null);
        check(store.Read().Count == 0 && File.Exists(originalAudio) && File.Exists(moved), "forget all retains media");
        Console.WriteLine("PASS encoded history, target PCM, partial results, disabled or unavailable history, cancellation and deletion safety");

        foreach (var encoder in Enum.GetValues<VideoEncoder>())
        {
            var hardware = new ExportSettings(Folder("codec-" + encoder), OutputKind.Video, Mp4Mode: VideoMode.Quality,
                VideoValue: 21, AacKbps: 128) { Encoder = encoder, FillMissing = true };
            if (!await VideoEncoding.AvailableAsync(engine, encoder))
            {
                await Throws<InvalidDataException>(() => exporter.ExportAsync(choice, hardware), "unavailable hardware fails explicitly");
                check(!Directory.EnumerateFileSystemEntries(hardware.Directory).Any(), "no output or temporary files without GPU");
                Console.WriteLine($"UNAVAILABLE {VideoEncoding.Id(encoder)} · refusal verified");
                continue;
            }
            foreach (var spec in new[] { hardware, hardware with { Mp4Mode = VideoMode.Bitrate, VideoValue = 800 } })
            {
                var first = await new ExportSession(engine, spec, store).RunAsync(choice);
                check(first.Created == 1 && first.Report.Files[0].Tracks.All(t => t is
                    { EncodingInputHash.Length: 64, OutputHash.Length: 64, SourceHash: null }), "two encoded tracks");
                var read = await engine.ProbeAsync(first.Report.Mp4!, default);
                check(read.Tracks.Count == 2 && read.Tracks[0] is { Codec: "h264", Width: 640, Height: 360 } &&
                    read.Tracks[1].Codec == "aac", "actual codec and dimensions");
                check((await new ExportSession(engine, spec, store).RunAsync(choice)).Created == 0, "reuse with matching settings");
                check(!(await new ExportSession(engine, spec with { AacKbps = 160 }, store).InspectAsync(choice)).Complete,
                    "different AAC rate rejected");
            }
            Console.WriteLine($"PASS {VideoEncoding.Id(encoder)} quality and bitrate, AAC, fingerprints and repeated check");
        }
    }
}
