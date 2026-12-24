using System.Text.Json;
using Microsoft.Data.Sqlite;
using static BilibiliVideoConverter.Core.MediaText;

namespace BilibiliVideoConverter.Core;

public sealed record HistoryHint(string SourceKey, string BvId, string Part, string Path);

public sealed record HistoryEntry(long Id, DateTime SavedUtc, DateTime? VerifiedUtc, string Title, string OriginalTitle,
    string BvId, string Uploader, string Part, string SourceKey, ExportSettings Options, ExportedFile File,
    long Size, long Modified, bool Discovered)
{
    public bool Video => File.Tracks.Any(t => t.Track.Source.Video);
    public ExportResult Report => new([File], "", Options.StrictLossless);
    public bool Unchanged()
    {
        var info = new FileInfo(File.Path);
        return info.Exists && info.Length == Size && info.LastWriteTimeUtc.Ticks == Modified;
    }
}

// Each row represents one actual file. A two-file export is committed in one SQLite transaction.
// History is advisory. Callers must re-read media before trusting an old fingerprint.
public sealed class HistoryStore(string databasePath)
{
    private static readonly JsonSerializerOptions Json = new() { IgnoreReadOnlyProperties = true };
    private readonly string _path = Path.GetFullPath(databasePath);

    private SqliteConnection Open(bool readOnly = false)
    {
        if (!readOnly) Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _path, Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate,
            Pooling = false, DefaultTimeout = 4
        }.ToString());
        try
        {
            db.Open();
            if (readOnly) return db;
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS exports(
                    id INTEGER PRIMARY KEY, saved INTEGER NOT NULL, verified INTEGER,
                    title TEXT NOT NULL, original TEXT NOT NULL, bv TEXT NOT NULL, uploader TEXT NOT NULL,
                    part TEXT NOT NULL, source TEXT NOT NULL, folder TEXT NOT NULL, path TEXT NOT NULL,
                    size INTEGER NOT NULL, modified INTEGER NOT NULL, options TEXT NOT NULL,
                    report TEXT NOT NULL, discovered INTEGER NOT NULL);
                CREATE INDEX IF NOT EXISTS by_folder ON exports(folder, saved DESC);
                CREATE INDEX IF NOT EXISTS by_path ON exports(path);
                """;
            cmd.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    private static string Folder(string directory) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).ToUpperInvariant();

    // Filename hints do not need the settings or full track-report JSON.
    public IReadOnlyList<HistoryHint> ReadHints(string directory, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!File.Exists(_path)) return [];
        using var db = Open(readOnly: true);
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT source,bv,part,path FROM exports WHERE folder=$folder";
        cmd.Parameters.AddWithValue("$folder", Folder(directory));
        using var reader = cmd.ExecuteReader();
        var results = new List<HistoryHint>();
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            results.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }
        return results;
    }

    public IReadOnlyList<HistoryEntry> Read(string? directory = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!File.Exists(_path)) return [];
        using var db = Open(readOnly: true);
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id,saved,verified,title,original,bv,uploader,part,source,options,report,size,modified,discovered
            FROM exports
            """ + (directory == null ? "" : " WHERE folder=$folder") + " ORDER BY saved DESC,id DESC";
        if (directory != null) cmd.Parameters.AddWithValue("$folder", Folder(directory));
        using var reader = cmd.ExecuteReader();
        var results = new List<HistoryEntry>();
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            var options = JsonSerializer.Deserialize<ExportSettings>(reader.GetString(9), Json);
            var file = JsonSerializer.Deserialize<ExportedFile>(reader.GetString(10), Json);
            if (options == null || file == null || !Path.IsPathFullyQualified(file.Path) ||
                file.Tracks is not { Count: > 0 } || file.Tracks.Any(t => t?.Track?.Source?.File == null))
                throw new InvalidDataException(Pick("历史记录格式异常。", "Invalid history record."));
            results.Add(new(reader.GetInt64(0), new(reader.GetInt64(1), DateTimeKind.Utc),
                reader.IsDBNull(2) ? null : new DateTime(reader.GetInt64(2), DateTimeKind.Utc),
                reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6),
                reader.GetString(7), reader.GetString(8), options, file, reader.GetInt64(11), reader.GetInt64(12), reader.GetBoolean(13)));
        }
        return results;
    }

    public IReadOnlyList<HistoryEntry> Save(Selection selection, ExportSettings options, ExportResult result, bool discovered = false)
    {
        if (result.Files.Count == 0) return [];
        var added = new List<HistoryEntry>();
        using var db = Open();
        using var tx = db.BeginTransaction();
        var now = DateTime.UtcNow.Ticks;
        foreach (var file in result.Files)
        {
            var info = new FileInfo(file.Path);
            if (!info.Exists) throw new FileNotFoundException(Pick("无法记录已移动的成品。", "The output moved before it could be recorded."));
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO exports(saved,verified,title,original,bv,uploader,part,source,folder,path,size,modified,options,report,discovered)
                VALUES ($saved,$verified,$title,$original,$bv,$uploader,$part,$source,$folder,$path,$size,$modified,$options,$report,$discovered) RETURNING id
                """;
            var args = cmd.Parameters;
            args.AddWithValue("$saved", now);
            args.AddWithValue("$verified", result.Verified ? now : DBNull.Value);
            args.AddWithValue("$title", selection.Name);
            args.AddWithValue("$original", selection.Item.Title);
            args.AddWithValue("$bv", selection.Item.BvId);
            args.AddWithValue("$uploader", selection.Item.Uploader);
            args.AddWithValue("$part", selection.Item.Part);
            args.AddWithValue("$source", selection.Item.Key);
            args.AddWithValue("$folder", Folder(info.DirectoryName!));
            args.AddWithValue("$path", info.FullName);
            args.AddWithValue("$size", info.Length);
            args.AddWithValue("$modified", info.LastWriteTimeUtc.Ticks);
            args.AddWithValue("$options", JsonSerializer.Serialize(options, Json));
            args.AddWithValue("$report", JsonSerializer.Serialize(file, Json));
            args.AddWithValue("$discovered", discovered);
            long id = (long)cmd.ExecuteScalar()!;
            var saved = new DateTime(now, DateTimeKind.Utc);
            added.Add(new(id, saved, result.Verified ? saved : null, selection.Name, selection.Item.Title, selection.Item.BvId,
                selection.Item.Uploader, selection.Item.Part, selection.Item.Key, options, file, info.Length, info.LastWriteTimeUtc.Ticks, discovered));
        }
        tx.Commit();
        return added;
    }

    public void RecordCheck(HistoryEntry entry, ExportedFile file)
    {
        if (!string.Equals(entry.File.Path, file.Path, StringComparison.OrdinalIgnoreCase) ||
            file.Tracks.Count == 0 || file.Tracks.Any(t => t.OutputHash == null))
            throw new ArgumentException(Pick("校验记录不完整。", "Incomplete verification record."));
        var info = new FileInfo(file.Path);
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE exports SET verified=$now,report=$report,size=$size,modified=$modified
            WHERE id=$id AND path=$path AND saved=$saved
            """;
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.Ticks);
        cmd.Parameters.AddWithValue("$report", JsonSerializer.Serialize(file, Json));
        cmd.Parameters.AddWithValue("$size", info.Length);
        cmd.Parameters.AddWithValue("$modified", info.LastWriteTimeUtc.Ticks);
        cmd.Parameters.AddWithValue("$id", entry.Id);
        cmd.Parameters.AddWithValue("$path", entry.File.Path);
        cmd.Parameters.AddWithValue("$saved", entry.SavedUtc.Ticks);
        cmd.ExecuteNonQuery();
    }

    public void Forget(long? id)
    {
        if (!File.Exists(_path)) return;
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA secure_delete=ON; DELETE FROM exports" + (id == null ? "" : " WHERE id=$id");
        if (id != null) cmd.Parameters.AddWithValue("$id", id.Value);
        cmd.ExecuteNonQuery();
    }
}
