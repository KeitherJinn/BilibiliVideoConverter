using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BilibiliVideoConverter.Core;

public enum MatchKind { Exact, Numbered, Similar, Contains, All, History, Verified }

public sealed record ExportMatch(string Path, bool Video, long Size, DateTime ModifiedUtc, MatchKind Kind)
{
    public bool Verified { get; init; }
}

// A read-only, in-memory snapshot of files that could be exports. Names are not proof of content.
public sealed partial class ExportIndex
{
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".m4a", ".flac", ".wav", ".opus", ".ogg", ".ac3", ".eac3", ".mka", ".aac" };

    private sealed record Entry(ExportMatch File, string Stem, string Key, bool Numbered);
    private readonly List<Entry> _files = [];
    private readonly Dictionary<string, List<Entry>> _byNumber = new(StringComparer.Ordinal);
    private readonly string _folder;
    public int Unreadable { get; private set; }
    public bool FolderMissing { get; private set; }
    private ExportIndex(string directory) => _folder = Path.GetFullPath(directory);

    public static ExportIndex Read(string directory, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var index = new ExportIndex(directory);
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = false, RecurseSubdirectories = false,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
        };
        try
        {
            foreach (var info in new DirectoryInfo(index._folder).EnumerateFiles("*", options))
            {
                token.ThrowIfCancellationRequested();
                bool video = info.Extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                             info.Extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase);
                if ((!video && !AudioExtensions.Contains(info.Extension)) ||
                    info.Name.StartsWith(".bvc-", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (info.Length == 0) continue;
                    var file = new ExportMatch(info.FullName, video, info.Length, info.LastWriteTimeUtc, MatchKind.All);
                    var stem = Path.GetFileNameWithoutExtension(info.Name);
                    if (stem.Length > 0) index.Add(file, stem);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    index.Unreadable++;
                }
            }
        }
        catch (DirectoryNotFoundException) { index.FolderMissing = true; }
        return index;
    }

    private void Add(ExportMatch file, string stem)
    {
        AddEntry(stem, false);
        // Keep the literal title too. A trailing "(2)" may be part of an episode title.
        int offset = stem.LastIndexOf(" (", StringComparison.Ordinal);
        if (offset > 0 && stem.EndsWith(')') && stem[offset + 2] != '0' &&
            int.TryParse(stem.AsSpan(offset + 2, stem.Length - offset - 3), NumberStyles.None,
                CultureInfo.InvariantCulture, out int number) && number is >= 2 and <= 10000)
            AddEntry(stem[..offset], true);

        void AddEntry(string text, bool numbered)
        {
            var (key, group) = NormalizeTitle(text);
            var entry = new Entry(file, text, key, numbered);
            if (!_byNumber.TryGetValue(group, out var list)) _byNumber.Add(group, list = []);
            list.Add(entry);
            if (!numbered) _files.Add(entry);
        }
    }

    // Automatic hints deliberately require stronger evidence than an interactive keyword search.
    public IReadOnlyList<ExportMatch> Match(string title, string? originalTitle = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var found = new Dictionary<string, ExportMatch>(StringComparer.OrdinalIgnoreCase);
        Find(title);
        if (!string.IsNullOrWhiteSpace(originalTitle) && !string.Equals(title, originalTitle, StringComparison.OrdinalIgnoreCase))
            Find(originalTitle);
        return Sorted(found.Values);

        void Find(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            string stem = Names.ExportStem(name, _folder);
            var (key, group) = NormalizeTitle(stem);
            if (!_byNumber.TryGetValue(group, out var candidates)) return;
            foreach (var item in candidates)
            {
                token.ThrowIfCancellationRequested();
                MatchKind kind;
                if (stem.Equals(item.Stem, StringComparison.OrdinalIgnoreCase))
                    kind = item.Numbered ? MatchKind.Numbered : MatchKind.Exact;
                else if (Similar(key, item.Key)) kind = MatchKind.Similar;
                else continue;
                if (!found.TryGetValue(item.File.Path, out var prior) || prior.Kind > kind)
                    found[item.File.Path] = item.File with { Kind = kind };
            }
        }
    }

    public IReadOnlyList<ExportMatch> Search(string query, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(query)) return Sorted(_files.Select(e => e.File));
        var found = Match(query, token: token).ToDictionary(m => m.Path, StringComparer.OrdinalIgnoreCase);
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => Compact(word.Normalize(NormalizationForm.FormKC).ToUpperInvariant()))
            .Where(w => w.Length > 0).Distinct().ToArray();
        string phrase = query.Trim();
        foreach (var item in _files)
        {
            token.ThrowIfCancellationRequested();
            if (found.ContainsKey(item.File.Path)) continue;
            if (Path.GetFileName(item.File.Path).Contains(phrase, StringComparison.OrdinalIgnoreCase) ||
                (words.Length > 0 && words.All(word => item.Key.Contains(word, StringComparison.Ordinal))))
                found.Add(item.File.Path, item.File with { Kind = MatchKind.Contains });
        }
        return Sorted(found.Values);
    }

    private static ExportMatch[] Sorted(IEnumerable<ExportMatch> files) => files
        .OrderBy(f => f.Kind).ThenByDescending(f => f.ModifiedUtc)
        .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToArray();

    // Only drop explicit quality tags at the edges. Never discard arbitrary numbers or [P2].
    private const string BracketedTag = @"[\[【(]\s*(?:4K|8K|720P|1080P|2160P|HD|高清|超清|完整版|官方版|无损版)\s*[\]】)]";
    [GeneratedRegex(@"^(?:" + BracketedTag + @"\s*)+|(?:\s*" + BracketedTag + @"|[\s_-]+(?:720P|1080P|2160P|4K|8K))+$",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex QualityTag();

    private static (string Key, string Group) NormalizeTitle(string text)
    {
        string raw = text.Normalize(NormalizationForm.FormKC).ToUpperInvariant().Trim();
        string value = QualityTag().Replace(raw, "");
        if (string.IsNullOrWhiteSpace(value)) value = raw;
        // Take numeric groups before stripping punctuation so 1-12 and 11-2 remain distinct.
        var numbers = Episode().Matches(value).Select(v =>
            v.Value.TrimStart('0').Trim(' ', '(', ')', '[', ']', '【', '】') is { Length: > 0 } s ? s : "0");
        return (Compact(value), string.Join("/", numbers));
    }

    private static string Compact(string value)
    {
        var result = new StringBuilder(value.Length);
        foreach (var rune in value.EnumerateRunes())
            if (Rune.IsLetterOrDigit(rune)) result.Append(rune);
        return result.ToString();
    }

    [GeneratedRegex(@"\d+|第[〇零一二三四五六七八九十百千两]+[集期季部章节话回课篇]|[上中下][集篇部卷册]|[\[【(][上中下][\]】)]", RegexOptions.CultureInvariant)]
    private static partial Regex Episode();

    private static bool Similar(string x, string y)
    {
        int length = Math.Min(x.Length, y.Length);
        if (length == 0) return false;
        if (x == y) return true;
        if (length < 5) return false;
        if (length >= 6 && Math.Abs(x.Length - y.Length) <= Math.Min(length / 2, 12)
            && (x.Contains(y, StringComparison.Ordinal) || y.Contains(x, StringComparison.Ordinal))) return true;
        int limit = Math.Min(12, Math.Max(x.Length, y.Length) / 5);
        if (Math.Abs(x.Length - y.Length) > limit) return false;
        // One of limit + 1 disjoint fragments must survive any edit sequence within the budget.
        int width = x.Length / (limit + 1);
        for (int i = 0; i <= limit; i++)
            if (y.AsSpan().Contains(x.AsSpan(i * width, width), StringComparison.Ordinal))
                return WithinDistance(x, y, limit);
        return false;
    }

    // Banded Levenshtein distance; compare at most 2 * limit + 1 cells per row.
    private static bool WithinDistance(string x, string y, int limit)
    {
        Span<int> costs = stackalloc int[y.Length + 1];
        for (int j = 0; j <= Math.Min(y.Length, limit); j++) costs[j] = j;
        for (int i = 1; i <= x.Length; i++)
        {
            int start = Math.Max(1, i - limit), end = Math.Min(y.Length, i + limit);
            int previous = costs[start - 1];
            costs[start - 1] = start == 1 ? i : limit + 1;
            int best = limit + 1;
            for (int j = start; j <= end; j++)
            {
                int above = j > i + limit - 1 ? limit + 1 : costs[j];
                costs[j] = Math.Min(previous + (x[i - 1] == y[j - 1] ? 0 : 1),
                    1 + Math.Min(above, costs[j - 1]));
                previous = above;
                best = Math.Min(best, costs[j]);
            }
            if (best > limit) return false;
        }
        return costs[y.Length] <= limit;
    }
}
