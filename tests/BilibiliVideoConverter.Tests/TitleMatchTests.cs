using BilibiliVideoConverter.Core;

internal static class TitleMatchTests
{
    public static void Run(string work, Action<bool, string> check)
    {
        string dest = Path.Combine(work, "标题匹配 with spaces");
        check(ExportIndex.Read(dest).Search("").Count == 0 && !Directory.Exists(dest), "lookup must not create an output folder");
        Directory.CreateDirectory(dest);

        // The index should need only file names and file-system metadata, even for large media libraries.
        string Add(string name)
        {
            string path = Path.Combine(dest, name);
            File.WriteAllBytes(path, [1, 2, 3]);
            return path;
        }

        string[] videos = [".mp4", ".MKV"];
        string[] audios = [".mp3", ".M4A", ".flac", ".wav", ".opus", ".ogg", ".ac3", ".eac3", ".mka"];
        foreach (string ext in videos.Concat(audios)) Add("测试 Mix" + ext);
        foreach (string name in new[] { "测试 Mix.m4s", "测试 Mix.json", "测试 Mix.mp4.part", "测试 Mix.mp3.exe" }) Add(name);
        File.WriteAllBytes(Path.Combine(dest, "测试 Mix (2).mp4"), []);
        File.SetAttributes(Add("测试 Mix (3).mp3"), FileAttributes.Hidden);
        foreach (string dir in new[] { "subfolder", ".bvc-temp" })
        {
            Directory.CreateDirectory(Path.Combine(dest, dir));
            Add(Path.Combine(dir, "测试 Mix (4).mp4"));
        }

        var index = ExportIndex.Read(dest);
        var all = index.Search("");
        check(all.Count == videos.Length + audios.Length, "ignore hidden, empty, partial, unsupported and nested files");
        check(all.All(m => m.Size == 3 && m.ModifiedUtc == File.GetLastWriteTimeUtc(m.Path)), "candidate size and modification date");
        var pair = index.Match("测试 MIX");
        check(pair.Count == all.Count && pair.All(m => m.Kind == MatchKind.Exact), "case insensitive title and extensions");
        check(pair.Where(m => m.Video).Select(m => Path.GetExtension(m.Path)).ToHashSet().SetEquals(videos), "video formats");
        check(pair.Where(m => !m.Video).Select(m => Path.GetExtension(m.Path)).ToHashSet().SetEquals(audios), "standalone audio formats");
        check(index.Match("测试　ＭＩＸ！").Count == all.Count, "width, spaces and punctuation");
        check(index.Search("试 mi").Count == all.Count, "partial title search");
        check(index.Match("完全不同的修改名称", "测试 Mix").Count == all.Count, "retained original title");
        check(index.Match("根本没有相同的名称").Count == 0, "unrelated title");

        string numbered = Add("每日课堂 (2).mp4");
        string nestedNumber = Add("每日课堂 (2) (3).mp3");
        string lastNumber = Add("每日课堂 (10000).mkv");
        string ep1 = Add("山谷里的天文摄影教程 - P1 星轨.mp4");
        string ep2 = Add("山谷里的天文摄影教程 - P2 星轨.m4a");
        string near = Add("Exploring a silent mountain.mp3");
        string exact = Add("飞鸟.mp4");
        Add("飞鱼.mp3");
        string cleaned = Add("路口：春／夏？.mp4");
        string device = Add("_CON.wav");
        string longTitle = string.Concat(Enumerable.Repeat("漫步🌿", 90));
        string stem = Names.ExportStem(longTitle, dest);
        check(stem == Names.Clean(longTitle, Math.Clamp(240 - dest.Length - 12, 16, 200)), "respect exporter path budget");
        string shortened = Add(stem + " (2).m4a");
        string tagged = Add("【高清】海岸线漫游攻略 - P03 - 1080p.MP4");
        string upper = Add("美术馆的奇妙之旅（上）.wav");
        Add("美术馆的奇妙之旅（下）.wav");
        string part = Add("户外教学 第一集.mp4");
        Add("户外教学 第二集.mp4");
        string units = Add("年度嘉年华 1-12.mp4");
        Add("年度嘉年华 11-2.mp4");
        string extended = Add("【现场】初夏的城市夜景.flac");
        string marked = Add("【4K】.mkv");
        Add(".bvc-staged.mp4");

        index = ExportIndex.Read(dest);
        var duplicates = index.Match("每日课堂");
        check(duplicates.Any(m => m.Path == numbered && m.Kind == MatchKind.Numbered), "first copy number");
        check(duplicates.Any(m => m.Path == lastNumber && m.Kind == MatchKind.Numbered), "last copy number");
        var literalNumber = index.Match("每日课堂 (2)");
        check(literalNumber.Any(m => m.Path == numbered && m.Kind == MatchKind.Exact), "title itself ends in parentheses");
        check(literalNumber.Any(m => m.Path == nestedNumber && m.Kind == MatchKind.Numbered), "numbered copy of numbered title");
        check(index.Match("山谷里的天文摄影教程 - P1 星轨").Single().Path == ep1, "do not conflate P1 and P2");
        check(index.Match("山谷里的天文摄影教程 - P2 星轨").Single().Path == ep2, "keep distinct part numbers");
        check(index.Match("Exploring a silent mountaim").Any(m => m.Path == near && m.Kind == MatchKind.Similar),
            "single typo in long title");
        check(index.Search("Exploring a silent mountaim").Any(m => m.Path == near), "interactive fuzzy lookup");
        check(index.Match("飞鸟").Single().Path == exact, "avoid near matches for short titles");
        check(index.Match("路口:春/夏?").Any(m => m.Path == cleaned && m.Kind == MatchKind.Exact), "Windows-safe replacements");
        check(index.Match("CON").Any(m => m.Path == device), "reserved device name");
        check(index.Match(longTitle).Any(m => m.Path == shortened && m.Kind == MatchKind.Numbered), "shortened numbered name");
        check(index.Search("星轨").Select(m => m.Path).ToHashSet().SetEquals([ep1, ep2]), "search across parts");
        check(index.Match("海岸线漫游攻略 P3").Single().Path == tagged, "edge annotations and leading zeros");
        check(index.Match("美术馆的奇妙之旅(上)").Single().Path == upper, "Chinese part markers");
        check(index.Match("户外教学第一集").Single().Path == part, "Chinese episode numbers");
        check(index.Match("年度嘉年华 1-12").Single().Path == units, "separate numeric groups");
        check(index.Match("初夏的城市夜景").Single().Path == extended, "long title with extra prefix");
        check(index.Match("【4K】").Single().Path == marked, "keep a title consisting solely of a tag");
        check(index.Search("攻略 海岸").Single().Path == tagged, "keywords in any order");
        check(index.Search("staged").Count == 0, "temporary files excluded");
        check(index.Search("每日课堂 (2)").First().Path == numbered, "literal name first");
        check(Names.Bytes(1) == "1 B" && Names.Bytes(2048) == "2 KB", "small nonempty files have visible size");

        var canceled = new CancellationToken(canceled: true);
        void CheckCancellation(Action run, string message)
        {
            try { run(); }
            catch (OperationCanceledException) { check(true, message); return; }
            check(false, message);
        }
        CheckCancellation(() => ExportIndex.Read(dest, canceled), "cancel folder scan");
        CheckCancellation(() => index.Match("每日课堂", token: canceled), "cancel automatic matches");
        CheckCancellation(() => index.Search("测试", canceled), "cancel interactive search");
        Console.WriteLine("PASS title matching, search, output filters and cancellation");
    }
}
