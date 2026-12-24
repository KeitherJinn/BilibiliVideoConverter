using System.Diagnostics;
using System.Text;
using System.Text.Json;
using BilibiliVideoConverter.Core;

Console.OutputEncoding = Encoding.UTF8;
string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
string tools = Path.Combine(root, "tools");
var engine = new Engine(tools);
var scanner = new Scanner(engine);
var exporter = new Exporter(engine);
var work = Path.Combine(root, "work", "test-" + Guid.NewGuid().ToString("N")[..8]);
Directory.CreateDirectory(work);
int tests = 0;
void Check(bool value, string description)
{
    if (!value) throw new Exception(description);
    Interlocked.Increment(ref tests);
}
async Task<string> Ffmpeg(params string[] options)
{
    var start = new ProcessStartInfo(Path.Combine(tools, "ffmpeg.exe"))
    {
        CreateNoWindow = true,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    foreach (string arg in new[] { "-nostdin", "-v", "error", "-xerror", "-n" }.Concat(options)) start.ArgumentList.Add(arg);
    using var p = Process.Start(start)!;
    var stdout = p.StandardOutput.ReadToEndAsync();
    var errors = p.StandardError.ReadToEndAsync();
    await p.WaitForExitAsync();
    Check(p.ExitCode == 0, "ffmpeg: " + await errors);
    return await stdout;
}

async Task VerifyReal(string cache, string dest)
{
    var scan = await scanner.ScanAsync([cache]);
    foreach (var issue in scan.Issues) Console.WriteLine("Warning: " + issue);
    Check(scan.Items.Count > 0, "No cached tracks");
    foreach (var item in scan.Items)
    {
        Console.WriteLine($"{item.Title} {Names.Clock(item.Duration)} {item.FileStem}");
        var choice = new Selection(item);
        var v = choice.Video!;
        var a = choice.Audio!;
        Check(v != null && a != null, "Missing stream");
        var r = await exporter.ExportAsync(choice, new(dest));
        var mp4 = await engine.ProbeAsync(r.Mp4!, default);
        var mp3 = await engine.ProbeAsync(r.Mp3!, default);
        Check(mp4.Title == item.Title && mp3.Title == item.Title, "Title mismatch");
        Check(Path.GetFileNameWithoutExtension(r.Mp4) == Path.GetFileNameWithoutExtension(r.Mp3), "Output pair mismatch");
        Check(mp3.Tracks.Single().Bitrate == 320000, "Wrong MP3 rate");
        Check(mp4.Tracks.Count == 2, "MP4 incomplete");
        var before = await Ffmpeg("-i", v!.File.Input, "-i", a!.File.Input, "-map", "0:" + v.Index, "-map", "1:" + a.Index, "-c", "copy", "-f", "streamhash", "-hash", "SHA256", "-");
        var after = await Ffmpeg("-i", r.Mp4!, "-map", "0:v", "-map", "0:a", "-c", "copy", "-f", "streamhash", "-hash", "SHA256", "-");
        string[] Hashes(string text) => text.Split('\n').Where(s => s.Length > 0 && char.IsDigit(s[0])).ToArray();
        Check(Hashes(before).Length == 2 && Hashes(before).SequenceEqual(Hashes(after)), "Media stream data changed");
        Console.WriteLine(string.Join("\n", Hashes(before)));
        await Ffmpeg("-i", r.Mp4!, "-i", r.Mp3!, "-map", "0:v", "-map", "0:a", "-map", "1:a", "-f", "null", "-");
        Console.WriteLine($"PASS {r.Mp4} {mp4.Tracks[0].Duration:0.000}s / {mp4.Tracks[1].Duration:0.000}s, hashes identical");
        Console.WriteLine($"PASS {r.Mp3} {mp3.Tracks[0].Duration:0.000}s {mp3.Tracks[0].Display}, both fully decoded");
        Check(r.Verified && r.TrackCount == 3 && !r.StrictLossless, "automatic desktop checks");
        var hashes = Hashes(before).Select(line => line.Split(',').Last().Trim()).ToArray();
        Check(r.Files[0].Tracks.Select(t => t.OutputHash).SequenceEqual(hashes), "reported stream hashes agree with independent FFmpeg run");
        Check(r.Files[1].Tracks.Single() is { SourceHash: null, OutputHash.Length: 64, Track.Method: Transfer.Encode }, "MP3 fingerprint only");
        var copy = new ExportSettings(dest, Sound: AudioFormat.Original, StrictLossless: true, VerifyHashes: false);
        foreach (VideoFormat format in Enum.GetValues<VideoFormat>())
        {
            var spec = copy with { Container = format };
            if (format == VideoFormat.Mkv && a.Codec is "aac" or "alac") spec = spec with { Sound = AudioFormat.M4a };
            var pair = await exporter.ExportAsync(choice, spec);
            var movie = pair.Files[0];
            var extracted = pair.Files[1];
            Check(pair.Verified && pair.StrictLossless && pair.TrackCount == 3, "strict checks cannot be turned off");
            Check(Path.GetExtension(movie.Path) == "." + format.ToString().ToLowerInvariant(), "container extension");
            Check(Path.GetFileNameWithoutExtension(movie.Path) == Path.GetFileNameWithoutExtension(extracted.Path), "strict pair names");
            Check(movie.Tracks.Select(t => t.OutputHash).SequenceEqual(hashes) && extracted.Tracks.Single().OutputHash == hashes[1], "strict copy hashes");
            Check(pair.Files.SelectMany(f => f.Tracks).All(t => t.Track.Method == Transfer.Copy && t.SourceHash == t.OutputHash), "only direct copying");
            await Ffmpeg("-i", movie.Path, "-i", extracted.Path, "-map", "0:v", "-map", "0:a", "-map", "1:a", "-f", "null", "-");
            var checkedAgain = await exporter.RecheckAsync(pair);
            Check(checkedAgain.Verified, "recheck of committed files");
            Console.WriteLine($"PASS strict {format} + {Path.GetExtension(extracted.Path)} · 3 streams match · rechecked and decoded");
        }
        foreach (var sound in new[] { AudioFormat.Flac, AudioFormat.Wav, AudioFormat.Alac })
        {
            var spec = new ExportSettings(dest, OutputKind.Audio, Sound: sound);
            var audioResult = await exporter.ExportAsync(choice, spec);
            var saved = audioResult.Files.Single();
            var check = saved.Tracks.Single();
            var probe = await engine.ProbeAsync(saved.Path, default);
            var stream = probe.Tracks.Single();
            Check(probe.Title == item.Title, "audio title " + sound);
            Check(audioResult.Verified && check.OutputHash == check.SourceHash && check.OutputHash?.Length == 64, "audio check " + sound);
            Check(stream.SampleRate == a.SampleRate && stream.Channels == a.Channels, "audio format " + sound);
            string digest = await Ffmpeg("-i", saved.Path, "-map", "0:a", "-c:a", check.Track.PcmCodec ?? "copy", "-f", "hash", "-hash", "sha256", "-");
            Check(digest.Contains(check.OutputHash!, StringComparison.OrdinalIgnoreCase), "independent full audio hash " + sound);
            await Ffmpeg("-i", saved.Path, "-map", "0:a", "-f", "null", "-");
            Console.WriteLine($"PASS {sound} {stream.Codec} {stream.Bits} bits · {check.Track.Method} {check.Track.PcmCodec} {check.OutputHash}");
        }
        if (a.Codec == "aac")
        {
            foreach (var sound in new[] { AudioFormat.Flac, AudioFormat.Wav, AudioFormat.Alac, AudioFormat.Mp3 })
                Check(Exporter.Problem(choice, copy with { Sound = sound }) != null, $"strict rejected AAC to {sound}");
        }
    }
}

if (args is ["--lossless"])
{
    Console.WriteLine(work);
    await LosslessTests.Run(engine, work, Ffmpeg, Check);
    Console.WriteLine($"PASS {tests} checks");
    return;
}

if (args is ["--sample-rates"])
{
    List<string> errors = [];
    Console.WriteLine(work);
    foreach (int hz in new[] { 8000, 11025, 12000, 16000, 22050, 24000, 32000, 44100, 48000, 96000 })
    {
        string input = Path.Combine(work, hz + ".wav");
        await Ffmpeg("-f", "lavfi", "-i", $"sine=f=330:r={hz}:d=1.2", "-c:a", "pcm_s16le", input);
        var audio = new Selection((await scanner.ScanAsync([input])).Items.Single());
        await Parallel.ForEachAsync(ExportSettings.StandardRates, new ParallelOptions { MaxDegreeOfParallelism = 3 }, async (kbps, _) =>
        {
            try
            {
                var spec = new ExportSettings(work, OutputKind.Audio, AudioMode.Cbr, kbps);
                var res = await exporter.ExportAsync(audio with { Title = $"{hz}-{kbps}" }, spec);
                var stream = (await engine.ProbeAsync(res.Mp3!, default)).Tracks.Single();
                Check(stream.Bitrate == kbps * 1000 && stream.SampleRate == spec.SampleRate(hz), "sample rate or bitrate");
            }
            catch (Exception e)
            {
                lock (errors) errors.Add($"{hz} Hz at {kbps} kbps: {e.Message}");
            }
        });
        Console.WriteLine($"Finished {hz} Hz, {errors.Count} cumulative errors");
    }
    foreach (string msg in errors) Console.WriteLine(msg);
    Check(errors.Count == 0, "sampling tests failed");
    Console.WriteLine($"PASS {tests} checks");
    return;
}

if (args is ["--formats"])
{
    Console.WriteLine(work);
    foreach (var sample in new[] {
        (V:"libx265", A:"flac", Format:"mkv", Codec:"hevc", Audio:"flac", Rate:96000, Ch:2),
        (V:"libaom-av1", A:"aac", Format:"mp4", Codec:"av1", Audio:"aac", Rate:44100, Ch:2),
        (V:"libvpx-vp9", A:"libopus", Format:"webm", Codec:"vp9", Audio:"opus", Rate:48000, Ch:2),
        (V:"libx264", A:"pcm_s16le", Format:"mov", Codec:"h264", Audio:"aac", Rate:48000, Ch:6),
        (V:"ffv1", A:"pcm_s16le", Format:"mkv", Codec:"h264", Audio:"aac", Rate:44100, Ch:1)
    })
    {
        string src = Path.Combine(work, sample.V + "." + sample.Format);
        string[] encoder = sample.V switch
        {
            "libx265" => ["-preset", "ultrafast", "-x265-params", "pools=2:log-level=error", "-pix_fmt", "yuv420p10le"],
            "libaom-av1" => ["-cpu-used", "8", "-row-mt", "1"],
            "libvpx-vp9" => ["-deadline", "realtime"],
            _ => []
        };
        await Ffmpeg(["-f","lavfi","-i","testsrc2=s=320x180:r=24:d=2","-f","lavfi","-i",$"sine=f=440:r={sample.Rate}:d=2",
            "-c:v",sample.V,"-threads","2",..encoder,"-c:a",sample.A,"-ac",sample.Ch.ToString(),src]);
        var items = await scanner.ScanAsync([src]);
        foreach (var x in items.Issues) Console.WriteLine(x);
        var pick = new Selection(items.Items.Single());
        var converted = await exporter.ExportAsync(pick, new ExportSettings(Path.Combine(work, "out")));
        var outMp4 = await engine.ProbeAsync(converted.Mp4!, default);
        var outMp3 = await engine.ProbeAsync(converted.Mp3!, default);
        Check(outMp4.Tracks[0].Codec == sample.Codec && outMp4.Tracks[1].Codec == sample.Audio, "MP4 video/audio codecs");
        Check(outMp4.Tracks[1].SampleRate == sample.Rate && outMp4.Tracks[1].Channels == sample.Ch, "MP4 sample/channel count");
        Check(outMp3.Tracks.Single().Channels == Math.Min(sample.Ch, 2), "MP3 downmix");
        await Ffmpeg("-i", converted.Mp4!, "-i", converted.Mp3!, "-map", "0:v", "-map", "0:a", "-map", "1:a", "-f", "null", "-");
        Console.WriteLine($"PASS {sample.Format} {sample.V}+{sample.A} -> {outMp4.Tracks[0].CodecName} / {outMp4.Tracks[1].Display}; {outMp3.Tracks[0].Display}");
    }
    Console.WriteLine($"PASS {tests} checks");
    return;
}

if (args is ["--large"])
{
    string chunk = Path.Combine(work, "clip.mp4");
    await Ffmpeg("-f", "lavfi", "-i", "testsrc2=s=3840x2160:r=60:d=1", "-an", "-c:v", "libx264", "-preset", "ultrafast", "-threads", "6", "-crf", "8", chunk);
    long bytes = new FileInfo(chunk).Length;
    int seconds = (int)(550L * 1024 * 1024 / bytes) + 1;
    var source = Path.Combine(work, "大文件.mp4");
    await Ffmpeg("-stream_loop", (seconds - 1).ToString(), "-i", chunk, "-f", "lavfi", "-i", $"sine=f=440:r=48000:d={seconds}",
        "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac", "-ac", "2", "-metadata", "title=大文件验证 4K60", source);
    Console.WriteLine($"Large file: {source} ({new FileInfo(source).Length} bytes)");
    Check(new FileInfo(source).Length > 512L * 1024 * 1024, "input too small");
    var huge = (await scanner.ScanAsync([source])).Items.Single();
    var before = await Ffmpeg("-i", source, "-map", "0:v", "-map", "0:a", "-c", "copy", "-f", "streamhash", "-hash", "SHA256", "-");
    var result = await exporter.ExportAsync(new Selection(huge), new ExportSettings(work));
    var after = await Ffmpeg("-i", result.Mp4!, "-map", "0:v", "-map", "0:a", "-c", "copy", "-f", "streamhash", "-hash", "SHA256", "-");
    Check(before == after, "large file hash mismatch");
    var media = await engine.ProbeAsync(result.Mp4!, default);
    var video = media.Tracks.First(t => t.Video);
    Check(video.Width == 3840 && video.Height == 2160 && video.Fps == 60, "4K dimensions and rate");
    Console.WriteLine($"PASS {video.Display}, {video.Duration}s, {new FileInfo(result.Mp4!).Length} bytes, both tracks identical");
    await Ffmpeg("-threads", "4", "-i", result.Mp4!, "-i", result.Mp3!, "-map", "0:v", "-map", "0:a", "-map", "1:a", "-f", "null", "-");
    Console.WriteLine($"PASS {tests} checks, decoded both");
    return;
}

if (args is ["--upgrade"])
{
    await UpgradeTests.Run(engine, work, Ffmpeg, Check);
    Console.WriteLine($"PASS {tests} checks");
    return;
}

if (args is ["--library", var sourceDir, var audioDir])
{
    await LibraryTests.Run(engine, work, Path.GetFullPath(sourceDir), Path.GetFullPath(audioDir), Check);
    Console.WriteLine($"PASS {tests} checks");
    return;
}

if (args is ["--cache", var cacheDir, var outputDir])
{
    await VerifyReal(Path.GetFullPath(cacheDir), Path.GetFullPath(outputDir));
    Console.WriteLine($"PASS {tests} checks");
    return;
}

Console.WriteLine(work);
TitleMatchTests.Run(work, Check);
if (args is ["--titles"])
{
    Console.WriteLine($"PASS {tests} checks");
    return;
}

Check(Names.Clean("CON") == "_CON", "reserved name");
Check(Names.Clean("A/B:乐曲?") == "A／B：乐曲？", "filename safety");
Check(Names.Clean("  . . ") == "未命名", "empty name");
Check(Names.Clean("a😀x", 2) == "a", "emoji boundary");
var file = Path.Combine(work, "片段 'example', [1] & 2.mp4");
const string title = "明天：音乐 / 演出？";
await Ffmpeg("-f", "lavfi", "-i", "testsrc2=s=640x360:r=30:d=2", "-f", "lavfi", "-i", "sine=f=330:r=48000:d=2",
    "-f", "lavfi", "-i", "sine=f=880:r=44100:d=2", "-map", "0:v", "-map", "1:a", "-map", "2:a",
    "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", "-ac", "2", "-metadata", "title=" + title,
    "-metadata:s:a:0", "language=eng", "-metadata:s:a:1", "language=zho", file);
var scan1 = await scanner.ScanAsync([file, file]);
var main = scan1.Items.Single();
Check(main.Audios.Count == 2 && main.Title == title, "metadata");
var selection = new Selection(main);
var settings = new ExportSettings(work, OutputKind.Audio);
async Task Rate(AudioMode mode, int rate)
{
    var result = await exporter.ExportAsync(selection with { Title = mode.ToString() + rate }, settings with { Mp3Mode = mode, Mp3Value = rate });
    var track = (await engine.ProbeAsync(result.Mp3!, default)).Tracks.Single();
    if (mode == AudioMode.Cbr) Check(track.Bitrate == rate * 1000L, $"{rate} kbps became {track.Bitrate}");
    Check(track.Codec == "mp3", "MP3 output");
    if (mode != AudioMode.Abr || rate % 10 == 0) Console.WriteLine($"{mode} {rate} -> {track.Bitrate} bps @ {track.SampleRate} Hz");
}

foreach (int rate in ExportSettings.StandardRates) await Rate(AudioMode.Cbr, rate);
for (int q = 0; q <= 9; q++) await Rate(AudioMode.Vbr, q);
int[] abr = args.Contains("--all-abr") ? Enumerable.Range(8, 313).ToArray() : [8, 23, 31, 32, 67, 123, 144, 159, 160, 161, 205, 255, 319, 320];
await Parallel.ForEachAsync(abr, new ParallelOptions { MaxDegreeOfParallelism = 3 }, async (r, _) => await Rate(AudioMode.Abr, r));
Console.WriteLine($"PASS all CBR, VBR and {abr.Length} ABR targets");

var target = Path.Combine(work, "输出");
var original = new ExportSettings(target);
var first = await exporter.ExportAsync(selection with { AudioIndex = 1 }, original);
Check(ExportSettings.MaxAac(selection.Audio!) == 576, "48 kHz stereo AAC limit");
var bounded = await exporter.ExportAsync(selection with { Title = "AAC ceiling" }, original with { Kind = OutputKind.Video, AacKbps = 900 });
Check(bounded.Note.Contains("576") && bounded.Mp3 == null, "AAC bitrate guidance");
Check((await engine.ProbeAsync(bounded.Mp4!, default)).Tracks[1].SampleRate == 48000, "AAC sample rate");
Check((await engine.ProbeAsync(first.Mp4!, default)).Tracks.Last().SampleRate == 44100, "track selection");
Check(Path.GetFileNameWithoutExtension(first.Mp4) == Names.Clean(title), "sanitized name");
Check((await engine.ProbeAsync(first.Mp3!, default)).Title == title, "ID3 title");
var second = await exporter.ExportAsync(selection, original with { Mp4Mode = VideoMode.Quality, VideoValue = 18, AacKbps = 256 });
Check(second.Mp4!.EndsWith(" (2).mp4") && second.Mp3!.EndsWith(" (2).mp3"), "pair collision");
var third = await exporter.ExportAsync(selection, original with { Kind = OutputKind.Video, Mp4Mode = VideoMode.Bitrate, VideoValue = 1500 });
Check(third.Mp4!.EndsWith(" (3).mp4") && third.Mp3 is null, "MP4 only");
Check((await engine.ProbeAsync(third.Mp4, default)).Tracks.First().Codec == "h264", "mp4 encoder");
var titleMatches = ExportIndex.Read(target).Match(title);
Check(titleMatches.Count(m => m.Video) == 3 && titleMatches.Count(m => !m.Video) == 2, "find all real exports by title");
Check(titleMatches.Select(m => m.Path).ToHashSet().SetEquals([first.Mp4!, first.Mp3!, second.Mp4!, second.Mp3!, third.Mp4!]),
    "find exact and numbered video/audio exports without unrelated files");

string raw = Path.Combine(work, "含空格, test", "1234");
Directory.CreateDirectory(raw);
var vf = Path.Combine(raw, "1234-1-100050.m4s");
var af = Path.Combine(raw, "1234-1-30280.m4s");
await Ffmpeg("-i", file, "-map", "0:v", "-c", "copy", "-map_metadata", "-1", "-movflags", "+frag_keyframe+empty_moov", "-f", "mp4", vf,
    "-map", "0:a:0", "-c", "copy", "-map_metadata", "-1", "-movflags", "+frag_keyframe+empty_moov", "-f", "mp4", af);
var origBytes = File.ReadAllBytes(af);
File.WriteAllBytes(af, [.. "000000000"u8, .. origBytes]);
File.WriteAllText(Path.Combine(raw, ".videoInfo"), JsonSerializer.Serialize(new { title = "中文 / 标题 🎶", status = "completed", p = 2, part = "第二段" }));
var testCache = (await scanner.ScanAsync([af])).Items.Single();
Check(testCache.Title == "中文 / 标题 🎶 - P2 第二段", "part title");
Check(testCache.Videos.Single().File.Prefix == 0 && testCache.Audios.Single().File.Prefix == 9, "offset");
Check(testCache.Audios.Single().Display.Contains("2 声道"), "default language");
try
{
    MediaText.English = true;
    var englishScan = await Task.Run(() => scanner.ScanAsync([raw, Path.Combine(raw, ".videoInfo")]));
    Check(englishScan.Issues.Single().Description == "Unsupported file type.", "English scan issue on worker thread");
    var englishItem = englishScan.Items.Single();
    Check(englishItem.Title == testCache.Title && englishItem.FileStem == testCache.FileStem, "stable title and file name across languages");
    Check(testCache.Audios.Single().Display.Contains("2 channels"), "relocalize existing track");
    var silentChoice = new Selection(englishItem, AudioIndex: -1);
    Check(Exporter.Problem(silentChoice, original) == "MP3 export requires an audio track.", "English error");
    Check(Exporter.Note(silentChoice, original) == "Silent video", "English compatibility note");
    var stages = new ExportStages();
    var fromCache = await exporter.ExportAsync(new(englishItem), original, progress: stages);
    Check(stages.Names.SetEquals(["Exporting MP4 and MP3", "Checking tracks and duration", "Verifying 1/3", "Verifying 2/3", "Verifying 3/3", "Done"]), "English export progress");
    Check((await engine.ProbeAsync(fromCache.Mp4!, default)).Title == testCache.Title, "cache title");
    Check(Path.GetFileNameWithoutExtension(fromCache.Mp4) == testCache.FileStem, "unchanged Chinese filename in English mode");
}
finally { MediaText.English = false; }
Check(testCache.Audios.Single().Display.Contains("2 声道"), "restore Chinese track display");
Check(File.ReadAllBytes(af).AsSpan(9).SequenceEqual(origBytes), "source unchanged");
File.WriteAllText(Path.Combine(raw, "videoInfo.json"), "{\"status\":\"downloading\",\"title\":\"test\"}");
Check((await scanner.ScanAsync([raw])).Items.Count == 0, "incomplete cache");
File.WriteAllText(Path.Combine(raw, "videoInfo.json"), "{invalid");
Check((await scanner.ScanAsync([raw])).Items.Single().Title == testCache.Title, "malformed metadata fallback");
var invalid = Path.Combine(work, "bad video.mp4");
File.WriteAllBytes(invalid, [0, 1, 2, 3, 4, 5, 6, 7, 8]);
var faulty = await scanner.ScanAsync([file, invalid]);
Check(faulty.Items.Count == 1 && faulty.Issues.Count == 1, "bad media does not block healthy files");
var singleAudio = (await scanner.ScanAsync([first.Mp3!])).Items.Single();
Check(singleAudio.Videos.Count == 0 && singleAudio.Audios.Count == 1, "audio file detection");
Check(Exporter.Problem(new(singleAudio), original) != null, "no video for MP4");
Check(Exporter.Problem(new(singleAudio), settings) == null, "valid audio file for MP3");
var audioFile = await exporter.ExportAsync(new(singleAudio, Title: "audio only"), settings with { Mp3Value = 128 });
Check((await engine.ProbeAsync(audioFile.Mp3!, default)).Tracks.Single().Bitrate == 128000, "audio-only conversion");
var noAudio = selection with { AudioIndex = -1 };
Check(Exporter.Problem(noAudio, original) != null, "reject MP3 when silent");
var silent = await exporter.ExportAsync(noAudio, original with { Kind = OutputKind.Video });
Check((await engine.ProbeAsync(silent.Mp4!, default)).Tracks.Single().Video, "video only");
using var stop = new CancellationTokenSource();
var beforeCancel = Directory.GetFiles(target).Length;
try
{
    await exporter.ExportAsync(selection, original, stop.Token, new StopImmediately(stop));
    throw new Exception("cancel did not stop");
}
catch (OperationCanceledException) { }
Check(Directory.GetFiles(target).Length == beforeCancel && !Directory.EnumerateDirectories(target).Any(), "cancel cleanup");
using var running = new CancellationTokenSource();
try
{
    await exporter.ExportAsync(selection, original with { Mp4Mode = VideoMode.Quality }, running.Token, new StopOnProgress(running));
    throw new Exception("in-flight cancellation did not stop");
}
catch (OperationCanceledException) { }
Check(Directory.GetFiles(target).Length == beforeCancel && !Directory.EnumerateDirectories(target).Any(), "in-flight cleanup");
var race = await Task.WhenAll(Enumerable.Range(1, 3).Select(_ => exporter.ExportAsync(selection with { Title = "并发" }, original)));
Check(race.Select(r => r.Mp4).Distinct().Count() == 3 && race.All(r => Path.ChangeExtension(r.Mp4, "mp3") == r.Mp3), "safe concurrent names");
File.AppendAllText(file, "changed");
try { await exporter.ExportAsync(selection, original); throw new Exception("changed file accepted"); }
catch (IOException) { }
Console.WriteLine($"PASS {tests} checks");

sealed class StopImmediately(CancellationTokenSource source) : IProgress<ExportProgress>
{
    public void Report(ExportProgress value) => source.Cancel();
}

sealed class ExportStages : IProgress<ExportProgress>
{
    public HashSet<string> Names { get; } = [];
    public void Report(ExportProgress value) => Names.Add(value.Stage);
}

sealed class StopOnProgress(CancellationTokenSource source) : IProgress<ExportProgress>
{
    public void Report(ExportProgress value)
    {
        if (value.Fraction > 0 && value.Fraction < 1) source.Cancel();
    }
}
