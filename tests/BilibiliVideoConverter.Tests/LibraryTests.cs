using BilibiliVideoConverter.Core;
using System.Security.Cryptography;

internal static class LibraryTests
{
    // Never export into either user-supplied directory. Only copies are used as the initial outputs.
    public static async Task Run(Engine engine, string work, string source, string existing, Action<bool, string> check)
    {
        var output = Directory.CreateDirectory(Path.Combine(work, "library")).FullName;
        var path = Path.Combine(work, "history.db");
        var store = new HistoryStore(path);
        var scan = await new Scanner(engine).ScanAsync([source], excludeOutput: existing);
        check(scan.Issues.Count == 0 && scan.Items.Count > 0, "scan the library");
        var inputs = ExportIndex.Read(existing).Search("").Where(f => !f.Video).ToArray();
        check(inputs.Length > 0, "provide existing audio files");
        var initial = new Dictionary<string, string>();
        string Hash(string file)
        {
            using var bytes = File.OpenRead(file);
            return Convert.ToHexString(SHA256.HashData(bytes));
        }
        foreach (var input in inputs)
        {
            string dest = Path.Combine(output, Path.GetFileName(input.Path));
            File.Copy(input.Path, dest);
            initial[dest] = Hash(input.Path);
        }
        Console.WriteLine($"Workspace: {work}");
        Console.WriteLine($"Scan {scan.Items.Count} items, {initial.Count} existing audio, " +
            $"{scan.Items.Count(x => x.BvId.Length > 0)} BV, {scan.Items.Count(x => x.Uploader.Length > 0)} uploader");
        var options = new ExportSettings(output, Sound: AudioFormat.Original, StrictLossless: true, VerifyHashes: false)
            { FillMissing = true };
        var run = new ExportSession(engine, options, store);
        var reused = new HashSet<string>();
        int created = 0;
        foreach (var item in scan.Items)
        {
            var result = await run.RunAsync(new(item));
            check(result.Report is { Verified: true, TrackCount: 3 } && result.Report.Files.Count == 2, "verified pair");
            check(result.Report.Files.SelectMany(f => f.Tracks).All(t => t.SourceHash == t.OutputHash && t.OutputHash?.Length == 64), "track equality");
            check(result.Report.Files.All(f => Path.GetDirectoryName(f.Path) == output), "isolated outputs");
            check(run.Warning == null, "history persisted");
            foreach (var file in result.Review!.Confirmed)
                check(!file.Video && initial.ContainsKey(file.File.Path) && reused.Add(file.File.Path), "existing file reused once");
            created += result.Created;
            Console.WriteLine($"Item {scan.Items.IndexOf(item) + 1}: {result.Created} new, {result.Review.Confirmed.Count} reused");
        }
        check(reused.Count == initial.Count && initial.All(p => Hash(p.Key) == p.Value), "all existing audio retained byte-for-byte");
        check(created == scan.Items.Count * 2 - inputs.Length, "only missing files created");
        var records = new HistoryStore(path).Read(output);
        check(records.Count == scan.Items.Count * 2 && records.All(h => h.Unchanged() && h.Report.Verified), "history reopened");
        check(records.Count(h => h.Discovered) == reused.Count, "discovery marked separately");
        check(records.Count(h => h.Video) == scan.Items.Count, "one video per item");
        check(records.All(h => scan.Items.Any(i => i.Key == h.SourceKey && i.BvId == h.BvId && h.Title == i.Title &&
            h.Uploader == i.Uploader && h.Options.StrictLossless)), "metadata roundtrip");
        var before = Directory.GetFiles(output).ToDictionary(p => p, Hash);
        var rerun = new ExportSession(engine, options, new HistoryStore(path));
        foreach (var item in scan.Items)
        {
            var result = await rerun.RunAsync(new(item));
            check(result.Created == 0 && result.Review!.Complete && result.Report.Verified, "repeated run produced no new files");
        }
        check(store.Read().Count == records.Count, "no duplicate records");
        check(Directory.GetFiles(output).Length == before.Count && before.All(p => Hash(p.Key) == p.Value), "unchanged after second pass");
        Console.WriteLine($"PASS first pass created {created}, reused {reused.Count}, second pass created 0, verified {records.Count} records");
    }
}
