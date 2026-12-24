using System.IO;
using System.Windows;
using System.Windows.Controls;
using BilibiliVideoConverter.Core;

namespace BilibiliVideoConverter;

public partial class MainWindow
{
    private CancellationTokenSource? _matchRead;
    internal string OutputFolder => _output;
    internal ExportIndex? MatchIndex { get; private set; }
    internal Task MatchTask { get; private set; } = Task.CompletedTask;

    private void ReviewMatches(object sender, RoutedEventArgs e)
    {
        if (Busy) return;
        var row = (sender as Button)?.DataContext as QueueRow;
        if (row?.ReviewError is { } error)
        {
            ShowInfo(row.Name, error);
            return;
        }
        new MatchWindow(this, row) { Owner = this }.ShowDialog();
    }

    internal Task RefreshMatchesAsync() => MatchTask = ReadMatchesAsync();

    private Task RefreshTemplateMatchesAsync() => MatchTask = ReadMatchesAsync(true);

    private async Task ReadMatchesAsync(bool delay = false)
    {
        _matchRead?.Cancel();
        using var operation = new CancellationTokenSource();
        _matchRead = operation;
        var token = operation.Token;
        var folder = _output;
        var template = TemplateBox.Text;
        var history = History;
        var items = _rows.Select(row => (Row: row, row.Choice, row.Review)).ToArray();
        FindIcon.Text = "\uE895";
        try
        {
            if (delay) await Task.Delay(200, token);
            var (index, results) = await Task.Run(() =>
            {
                var library = ExportIndex.Read(folder, token);
                var disk = library.Search("", token).ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase);
                IReadOnlyList<HistoryHint> saved = [];
                try { if (items.Length > 0 && history != null) saved = history.ReadHints(folder, token); }
                catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
                { /* Still provide filename hints if local history is unavailable. */ }
                var bySource = saved.ToLookup(h => h.SourceKey, StringComparer.OrdinalIgnoreCase);
                var byId = saved.Where(h => h.BvId.Length != 0).ToLookup(h => (h.BvId, h.Part));
                try { FileNaming.Validate(template); } catch (ArgumentException) { template = FileNaming.Default; }
                var results = items.Select(input =>
                {
                    token.ThrowIfCancellationRequested();
                    var choice = input.Choice;
                    var item = choice.Item;
                    var sources = item.Videos.Concat(item.Audios).Select(t => t.File.Path)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var matches = library.Match(choice.Name, item.Title, token)
                        .ToDictionary(f => f.Path, StringComparer.OrdinalIgnoreCase);
                    if (template != FileNaming.Default)
                        foreach (var match in library.Match(FileNaming.Render(choice, template), token: token))
                            if (!matches.TryGetValue(match.Path, out var prior) || prior.Kind > match.Kind)
                                matches[match.Path] = match;
                    foreach (var entry in bySource[item.Key].Concat(byId[(item.BvId, item.Part)]))
                        if (disk.TryGetValue(entry.Path, out var found))
                            matches.TryAdd(found.Path, found with { Kind = MatchKind.History });
                    var review = input.Review;
                    if (review != null && review.Confirmed.Any(proof => !disk.TryGetValue(proof.File.Path, out var found)
                        || found.Size != proof.Snapshot.Size || found.ModifiedUtc.Ticks != proof.Snapshot.Modified))
                        review = null;
                    foreach (var proof in review?.Confirmed ?? [])
                    {
                        string path = proof.File.Path;
                        var hint = matches.GetValueOrDefault(path) ?? disk[path] with { Kind = MatchKind.Verified };
                        matches[path] = hint with { Verified = true, Video = proof.Video };
                    }
                    var files = matches.Values.Where(f => !sources.Contains(f.Path))
                        .OrderByDescending(f => f.Verified).ThenBy(f => f.Kind)
                        .ThenByDescending(f => f.ModifiedUtc).ToArray();
                    return (Files: files, Review: review);
                }).ToArray();
                return (library, results);
            }, token);
            if (token.IsCancellationRequested) return;
            MatchIndex = index;
            for (int i = 0; i < items.Length; i++)
            {
                var row = items[i].Row;
                if (ReferenceEquals(row.Review, items[i].Review) && results[i].Review == null && row.Review != null)
                    row.SetReview(null);
                if (ReferenceEquals(row.Review, results[i].Review)) row.SetMatches(results[i].Files);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (token.IsCancellationRequested) return;
            MatchIndex = null;
            foreach (var row in _rows) { row.SetMatches([]); row.SetReview(null); }
        }
        finally
        {
            if (_matchRead == operation)
            {
                _matchRead = null;
                if (_ready && !Busy && !token.IsCancellationRequested) UpdateList();
                FindIcon.Text = !token.IsCancellationRequested && (MatchIndex == null || MatchIndex.Unreadable > 0)
                    ? "\uE7BA" : "\uE721";
            }
        }
    }
}
