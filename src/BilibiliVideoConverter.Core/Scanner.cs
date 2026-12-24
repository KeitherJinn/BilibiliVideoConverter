using System.Text.Json;
using System.Text.RegularExpressions;

namespace BilibiliVideoConverter.Core;

public sealed partial class Scanner(Engine engine)
{
    public static readonly string[] Extensions =
      [".m4s",".mp4",".mkv",".mov",".webm",".flv",".avi",".wmv",".m4v",".ts",".mts",".m2ts",".mpg",".mpeg",
       ".m4a",".mp3",".aac",".wav",".flac",".ogg",".opus",".wma",".ac3",".eac3",".ape",".aiff",".mka"];
    public static string DefaultCache => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "bilibili");
    public static string DefaultOutput => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "BilibiliVideoConverter");

    [GeneratedRegex(@"^(\d+-\d+)-\d+(?:-\d+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex DashId();

    private static string GroupKey(string file)
    {
        var match = DashId().Match(Path.GetFileNameWithoutExtension(file));
        return match.Success ? match.Groups[1].Value : "";
    }
    private static bool IsSegment(string file) => string.Equals(Path.GetExtension(file), ".m4s", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> Walk(string root, List<ScanIssue> issues, CancellationToken ct, string? excluded)
    {
        if (File.Exists(root))
        {
            if (IsSegment(root))
            {
                // Selecting either half includes its siblings, but never another episode.
                string[] files;
                try { files = Directory.GetFiles(Path.GetDirectoryName(root)!, "*.m4s"); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { issues.Add(new(root, e.Message)); yield break; }
                foreach (var f in files.Where(f => GroupKey(f) == GroupKey(root))) yield return f;
            }
            else if (Extensions.Contains(Path.GetExtension(root), StringComparer.OrdinalIgnoreCase)) yield return root;
            else issues.Add(new(root, MediaText.Pick("文件类型不支持。", "Unsupported file type.")));
            yield break;
        }
        var dirs = new Stack<string>();
        dirs.Push(root);
        while (dirs.TryPop(out var dir))
        {
            ct.ThrowIfCancellationRequested();
            bool output = excluded != null && Path.TrimEndingDirectorySeparator(dir).Equals(excluded, StringComparison.OrdinalIgnoreCase);
            if (output && dir != root) continue;
            string[] files;
            try
            {
                var opt = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
                files = Directory.GetFiles(dir, "*", opt);
                foreach (var sub in Directory.GetDirectories(dir, "*", opt))
                    if (!Path.GetFileName(sub).StartsWith(".bvc-", StringComparison.OrdinalIgnoreCase)) dirs.Push(sub);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                issues.Add(new(dir, e.Message)); continue;
            }
            foreach (var f in files)
            {
                if (output && !IsSegment(f)) continue;
                if (Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)
                    && !Path.GetFileName(f).StartsWith(".bvc-", StringComparison.OrdinalIgnoreCase))
                    yield return f;
            }
        }
    }

    public async Task<ScanResult> ScanAsync(IEnumerable<string> inputs, CancellationToken ct = default,
        IProgress<string>? progress = null, string? excludeOutput = null)
    {
        var issues = new List<ScanIssue>();
        var items = new List<MediaItem>();
        string? excluded = excludeOutput == null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(excludeOutput));
        var groups = inputs.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(p => Walk(p, issues, ct, excluded)).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .GroupBy(p => IsSegment(p) ? Path.GetDirectoryName(p) + "|" + GroupKey(p) : p, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        int current = 0;
        foreach (var group in groups)
        {
            ct.ThrowIfCancellationRequested();
            string path = group.First();
            bool cache = IsSegment(path);
            string dir = Path.GetDirectoryName(path)!;
            string source = cache ? dir : path;
            progress?.Report($"{MediaText.Pick("正在识别", "Scanning")}  {++current} / {groups.Length}    {Path.GetFileName(source)}");
            var meta = cache ? ReadCacheInfo(dir) : new Info("", "", 0);
            if (meta.Status is "downloading" or "pending" or "paused" or "failed" or "waiting")
            {
                issues.Add(new(dir, MediaText.Pick("缓存还没有下载完成，已跳过。", "Skipped an incomplete download.")));
                continue;
            }
            var tracks = new List<Track>();
            string title = meta.Name;
            foreach (string file in group)
            {
                try
                {
                    var probe = await engine.ProbeAsync(file, ct).ConfigureAwait(false);
                    tracks.AddRange(probe.Tracks);
                    if (title.Length == 0) title = probe.Title;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
                {
                    issues.Add(new(file, e.Message));
                }
            }
            if (tracks.Count == 0) continue;
            var video = tracks.Where(t => t.Video).OrderByDescending(t => (long)t.Width * t.Height)
                .ThenByDescending(t => t.Fps).ThenByDescending(t => t.Bitrate).ThenByDescending(t => t.Default).ToList();
            var audio = tracks.Where(t => !t.Video).OrderByDescending(t => !cache && t.Default)
                .ThenByDescending(t => t.Codec is "flac" or "alac").ThenByDescending(t => t.Channels)
                .ThenByDescending(t => t.Bitrate).ThenByDescending(t => t.SampleRate).ToList();
            if (title.Length == 0) title = Names.Title(cache ? Path.GetFileName(dir) : Path.GetFileNameWithoutExtension(path));
            if (title.Length == 0) title = "未命名";
            if (cache && meta.Duration > 0 && tracks.All(t => t.Duration > 0 && t.Duration < meta.Duration - Math.Max(4, meta.Duration * 0.05)))
                issues.Add(new(source, MediaText.Pick("媒体时长比缓存信息短，请确认下载完整。",
                    "The media is shorter than its cache metadata indicates. Check that the download is complete.")));
            string? cover = cache ? new[] { "image.jpg", "cover.jpg", "group.jpg", "cover.png" }.Select(f => Path.Combine(dir, f)).FirstOrDefault(File.Exists) : null;
            items.Add(new MediaItem(group.Key, title, source, cache, video, audio, cover)
            {
                BvId = meta.BvId, Uploader = meta.Uploader, Part = meta.Part, PartTitle = meta.PartTitle
            });
        }
        return new ScanResult(items, issues);
    }

    internal record Info(string Name, string Status, double Duration, string BvId = "", string Uploader = "",
        string Part = "", string PartTitle = "");

    private static Info ReadCacheInfo(string folder)
    {
        foreach (string file in new[] { "videoInfo.json", ".videoInfo", "entry.json", "videoInfo", "index.json", "video.json", "..\\entry.json" })
        {
            string path = Path.Combine(folder, file);
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length is 0 or > 4194304 || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { AllowTrailingCommas = true });
                var obj = doc.RootElement;
                if (obj.Child("data").ValueKind == JsonValueKind.Object) obj = obj.Child("data");
                string First(params string[] choices) => choices.Select(Names.Title).FirstOrDefault(x => x.Length > 0) ?? "";
                string main = First(obj.Text("title"), obj.Text("videoTitle"), obj.Text("groupTitle"), obj.Text("name"));
                var page = obj.Child("page_data");
                string part = First(page.Text("part"), obj.Text("part"), obj.Text("partTitle"), obj.Text("epTitle"), obj.Child("ep").Text("index_title"));
                string pageNo = First(page.Text("page"), obj.Text("page"), obj.Text("p"));
                string title = main;
                if (part.Length > 0 && !main.Contains(part, StringComparison.OrdinalIgnoreCase) && part != "正片")
                {
                    string number = int.TryParse(pageNo, out var p) && p > 0 ? $"P{p} " : "";
                    title = main.Length == 0 ? part : $"{main} - {number}{part}";
                }
                string status = obj.Text("status").ToLowerInvariant();
                if (title.Length > 0 || status.Length > 0)
                {
                    string bv = First(obj.Text("bvid"), obj.Text("bvId"), page.Text("bvid"));
                    string author = First(obj.Text("uname"), obj.Child("owner").Text("name"), obj.Text("upName"),
                        obj.Text("author"), obj.Text("owner_name"));
                    string number = int.TryParse(pageNo, out int value) && value > 0 ? $"P{value}" : Names.Title(pageNo);
                    return new Info(Names.Title(title), status, obj.Number("duration"), bv, author, number, part);
                }
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        }
        return new Info("", "", 0);
    }
}
