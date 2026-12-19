using System.Text.Json;
using BilibiliVideoConverter.Core;

internal static class LosslessTests
{
    private sealed class OnProgress(Action<ExportProgress> action) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress progress) => action(progress);
    }

    public static async Task Run(Engine engine, string work, Func<string[], Task<string>> ffmpeg, Action<bool, string> check)
    {
        var scanner = new Scanner(engine);
        var exporter = new Exporter(engine);
        string dest = Path.Combine(work, "文件夹 with spaces");
        string input = Path.Combine(work, "multi.mp4");
        await ffmpeg(["-f", "lavfi", "-i", "testsrc2=s=160x90:r=24:d=1", "-f", "lavfi", "-i", "sine=f=220:r=44100:d=1",
            "-f", "lavfi", "-i", "sine=f=880:r=48000:d=1", "-map", "0:v", "-map", "1:a", "-map", "2:a",
            "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", "-metadata", "title=缓存 / test", input]);
        var item = (await scanner.ScanAsync([input])).Items.Single();
        var selected = new Selection(item, AudioIndex: 1);
        var strict = new ExportSettings(dest, Sound: AudioFormat.Original, StrictLossless: true, VerifyHashes: false);
        var old = JsonSerializer.Deserialize<ExportSettings>("""{"Directory":"D:\\dest","Kind":2,"Mp3Mode":1,"Mp3Value":0,"WantsMp3":true}""")!;
        check(old.Kind == OutputKind.Audio && old.Sound == AudioFormat.Mp3 && old.VerifyHashes && !old.StrictLossless &&
            old.Mp3Mode == AudioMode.Vbr && old.Mp3Value == 0, "1.0 MP3 preferences");
        var restored = JsonSerializer.Deserialize<ExportSettings>(JsonSerializer.Serialize(strict))!;
        check(restored == strict && restored.CheckHashes, "strict preferences override disabled checks");

        async Task Rejected(Selection pick, ExportSettings options)
        {
            check(Exporter.Problem(pick, options) != null, "preflight rejection");
            try { await exporter.ExportAsync(pick, options); throw new Exception("incompatible job accepted"); }
            catch (InvalidDataException) { }
        }

        foreach (var format in new[] { AudioFormat.Mp3, AudioFormat.Flac, AudioFormat.Alac, AudioFormat.Wav })
            await Rejected(selected, strict with { Sound = format });
        await Rejected(selected, strict with { Mp4Mode = VideoMode.Quality, VideoValue = 0 });
        await Rejected(selected, strict with { AacKbps = 256 });
        await Rejected(selected with { AudioIndex = -1 }, strict);
        await Rejected(selected with { VideoIndex = -1 }, strict);
        check(!Directory.Exists(dest), "rejected jobs created nothing");
        var mkv = strict with { Container = VideoFormat.Mkv, Sound = AudioFormat.M4a };
        var pair = await exporter.ExportAsync(selected, mkv);
        check(pair.Verified && pair.StrictLossless && pair.TrackCount == 3, "forced hashes for strict pair");
        check(pair.Files.Select(f => Path.GetExtension(f.Path)).SequenceEqual([".mkv", ".m4a"]), "strict file types");
        check(pair.Files[0].Tracks[1].OutputHash == pair.Files[1].Tracks[0].OutputHash, "same chosen audio for both files");
        check(pair.Files[1].Tracks[0].Track.Source.Index == 2, "chosen track index");
        check((await engine.ProbeAsync(pair.Files[1].Path, default)).Tracks.Single().SampleRate == 48000, "chosen track properties");
        var second = await exporter.ExportAsync(selected, strict);
        check(second.Files[0].Path.EndsWith(" (2).mp4") && second.Files[1].Path.EndsWith(" (2).m4a"), "different video extensions share audio name collision");
        var noSound = await exporter.ExportAsync(selected with { AudioIndex = -1 }, mkv with { Kind = OutputKind.Video });
        check(noSound.Files.Single().Tracks.Single().Track.Source.Video && noSound.Verified, "strict silent video");
        var uncheckedResult = await exporter.ExportAsync(selected, new(dest, OutputKind.Audio, Sound: AudioFormat.M4a, VerifyHashes: false));
        check(!uncheckedResult.Verified && uncheckedResult.Files[0].Tracks[0].SourceHash == null, "hash opt-out");
        var manual = await exporter.RecheckAsync(uncheckedResult);
        check(manual.Verified && manual.Files[0].Tracks[0].SourceHash == pair.Files[1].Tracks[0].OutputHash, "manual check includes source");
        var encoded = await exporter.ExportAsync(selected, new(dest, Mp4Mode: VideoMode.Quality, AacKbps: 128));
        check(encoded.Files.SelectMany(f => f.Tracks).All(t => t is { Track.Method: Transfer.Encode, SourceHash: null, OutputHash.Length: 64 }),
            "transcode fingerprints are never marked as source matches");
        Console.WriteLine("PASS preflight, selected tracks, manual and automatic verification");

        string incompatible = Path.Combine(work, "FFV1.mkv");
        await ffmpeg(["-f", "lavfi", "-i", "testsrc2=s=160x90:r=25:d=1", "-f", "lavfi", "-i", "sine=r=48000:d=1",
            "-c:v", "ffv1", "-c:a", "pcm_s24le", "-ac", "2", incompatible]);
        var pcm = new Selection((await scanner.ScanAsync([incompatible])).Items.Single());
        await Rejected(pcm, strict with { Kind = OutputKind.Video });
        await Rejected(pcm, mkv with { Kind = OutputKind.Audio });
        var preserved = await exporter.ExportAsync(pcm, mkv with { Sound = AudioFormat.Wav });
        check(preserved.Files.SelectMany(f => f.Tracks).All(t => t.Track.Method == Transfer.Copy && t.SourceHash == t.OutputHash),
            "strict MKV retains FFV1 + PCM");
        var uncheckedPcm = new ExportSettings(dest, OutputKind.Audio);
        foreach (var codec in new[] { AudioFormat.Flac, AudioFormat.Alac })
        {
            var audio = await exporter.ExportAsync(pcm, uncheckedPcm with { Sound = codec });
            var status = audio.Files[0].Tracks.Single();
            check(status.Track.Method == Transfer.Pcm && status.Track.PcmCodec == "pcm_s24le" && status.SourceHash == status.OutputHash,
                "24-bit source PCM " + codec);
        }
        Console.WriteLine("PASS incompatible MP4 rejected, MKV copied, PCM verified");

        var uneven = Path.Combine(work, "tail.mp4");
        await ffmpeg(["-f", "lavfi", "-i", "testsrc2=s=160x90:r=25:d=1", "-f", "lavfi", "-i", "sine=r=48000:d=4.5",
            "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", uneven]);
        var tail = new Selection((await scanner.ScanAsync([uneven])).Items.Single());
        var full = await exporter.ExportAsync(tail, mkv with { Kind = OutputKind.Video });
        var streams = (await engine.ProbeAsync(full.Files.Single().Path, default)).Tracks;
        check(full.Verified && streams[0].Duration is > 0.95 and < 1.1 && streams[1].Duration is > 4.45 and < 4.6,
            "Matroska per-track duration and long audio tail");
        var surround = Path.Combine(work, "surround.wav");
        await ffmpeg(["-f", "lavfi", "-i", "sine=r=48000:d=1", "-ch_layout", "5.1(side)", "-c:a", "pcm_s24le", surround]);
        var side = new Selection((await scanner.ScanAsync([surround])).Items.Single());
        await Rejected(side, uncheckedPcm with { Sound = AudioFormat.Alac });
        var surroundFlac = await exporter.ExportAsync(side, uncheckedPcm with { Sound = AudioFormat.Flac });
        check(surroundFlac.Verified && (await engine.ProbeAsync(surroundFlac.Files[0].Path, default)).Tracks.Single().ChannelLayout == "5.1(side)",
            "keep side speakers in their original positions");
        await Rejected(selected with { AudioIndex = 6 }, strict with { Kind = OutputKind.Video });
        Console.WriteLine("PASS full audio tail, surround channel layout, invalid track index");

        foreach (var (codec, ext, sound, encoder, channels) in new[]
        {
            ("flac", "flac", AudioFormat.Flac, "flac", 6),
            ("alac", "m4a", AudioFormat.Alac, "alac", 2),
            ("mp3", "mp3", AudioFormat.Mp3, "libmp3lame", 1),
            ("opus", "opus", AudioFormat.Original, "libopus", 2),
            ("vorbis", "ogg", AudioFormat.Original, "libvorbis", 2),
            ("ac3", "ac3", AudioFormat.Original, "ac3", 2),
            ("eac3", "eac3", AudioFormat.Original, "eac3", 2),
            ("pcm_s16le", "wav", AudioFormat.Wav, "pcm_s16le", 2),
            ("pcm_f32le", "wav", AudioFormat.Wav, "pcm_f32le", 2)
        })
        {
            var sample = Path.Combine(work, $"{codec}.{ext}");
            await ffmpeg(["-f", "lavfi", "-i", "sine=r=48000:d=1", "-ac", channels.ToString(), "-c:a", encoder, sample]);
            var pick = new Selection((await scanner.ScanAsync([sample])).Items.Single());
            var auto = strict with { Kind = OutputKind.Audio };
            var named = auto with { Sound = sound };
            check(Exporter.Preview(pick, auto).Formats == ext.ToUpperInvariant(), "auto extension " + codec);
            var output = await exporter.ExportAsync(pick, named);
            var track = output.Files.Single().Tracks.Single();
            check(track.Track.Codec == codec && track.Track.Source.Channels == channels && track.Track.Method == Transfer.Copy &&
                track.SourceHash == track.OutputHash && track.OutputHash?.Length == 64, "strict audio " + codec);
            check(Path.GetExtension(output.Files[0].Path) == "." + ext, "original extension " + codec);
            await ffmpeg(["-i", output.Files[0].Path, "-f", "null", "-"]);
            Console.WriteLine($"PASS original {codec} -> .{ext} ({channels} ch)");
        }

        // A valid replacement has the right duration, channels and sample rate. Only
        // the payload comparison distinguishes it from the selected source.
        var replacement = Path.Combine(work, "different.wav");
        await ffmpeg(["-f", "lavfi", "-i", "sine=f=800:r=48000:d=1", "-ac", "2", "-c:a", "pcm_s24le", replacement]);
        var staged = mkv with { Sound = AudioFormat.Wav, Directory = Path.Combine(work, "fail-closed") };
        bool swapped = false;
        var corrupt = new OnProgress(p =>
        {
            if (swapped || !p.Stage.Contains("校验轨道与时长")) return;
            string temp = Directory.EnumerateDirectories(staged.Directory, ".bvc-*").Single();
            File.Copy(replacement, Directory.EnumerateFiles(temp, "*.wav").Single(), true);
            swapped = true;
        });
        try
        {
            await exporter.ExportAsync(pcm, staged, progress: corrupt);
            throw new Exception("different audio accepted");
        }
        catch (InvalidDataException e) when (e.Message.Contains("SHA-256")) { }
        check(swapped && !Directory.EnumerateFileSystemEntries(staged.Directory).Any(), "hash mismatch left no file of either format");
        using var stop = new CancellationTokenSource();
        try
        {
            await exporter.ExportAsync(pcm, staged, stop.Token, new OnProgress(p =>
            {
                if (p.Stage.Contains("逐轨校验")) stop.Cancel();
            }));
            throw new Exception("hash cancellation ignored");
        }
        catch (OperationCanceledException) { }
        check(!Directory.EnumerateFileSystemEntries(staged.Directory).Any(), "hash cancellation cleanup");

        var changed = preserved.Files[1].Path;
        File.Copy(replacement, changed, true);
        try { await exporter.RecheckAsync(preserved); throw new Exception("replaced output accepted"); }
        catch (InvalidDataException e) when (e.Message.Contains("SHA-256")) { }
        check(File.ReadAllBytes(changed).SequenceEqual(File.ReadAllBytes(replacement)), "manual verification is read-only");
        File.AppendAllText(input, "simulate cache change");
        check((await exporter.RecheckAsync(pair)).Verified, "stored references survive source changes");
        Console.WriteLine("PASS mismatch rejects both files, hash cancellation, read-only recheck");
    }
}
