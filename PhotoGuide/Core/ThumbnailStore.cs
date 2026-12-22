using Microsoft.Data.Sqlite;

namespace PhotoGuide.Core;

// One transaction per folder makes the change set visible to the other client at once.
internal sealed class ThumbnailStore : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly SqliteTransaction transaction;

    public ThumbnailStore(string database)
    {
        connection = new(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false }.ToString());
        connection.Open();
        using var schema = connection.CreateCommand();
        schema.CommandText = """
            CREATE TABLE IF NOT EXISTS thumbnails (
              path TEXT PRIMARY KEY, folder TEXT NOT NULL, bytes INTEGER NOT NULL,
              ticks INTEGER NOT NULL, edge INTEGER NOT NULL, width INTEGER NOT NULL,
              height INTEGER NOT NULL, png BLOB NOT NULL
            );
            CREATE INDEX IF NOT EXISTS by_folder ON thumbnails(folder);
            """;
        schema.ExecuteNonQuery();
        transaction = connection.BeginTransaction();
    }

    private SqliteCommand Command(string sql, params (string Key, object Value)[] parameters)
    {
        var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = sql;
        foreach (var (key, value) in parameters) cmd.Parameters.AddWithValue(key, value);
        return cmd;
    }

    public HashSet<string> Paths(string folder)
    {
        using var cmd = Command("SELECT path FROM thumbnails WHERE folder=$folder", ("$folder",folder));
        using var reader = cmd.ExecuteReader();
        var paths = new HashSet<string>();
        while (reader.Read()) paths.Add(reader.GetString(0));
        return paths;
    }

    public Preview? Get(PhotoFile f, int size)
    {
        using var cmd = Command("""
            SELECT width,height,png FROM thumbnails
            WHERE path=$p AND bytes=$b AND ticks=$t AND edge=$e
            """, ("$p", f.FullName), ("$b", f.Length), ("$t", f.LastWriteTimeUtc.Ticks), ("$e",size));
        using var r = cmd.ExecuteReader();
        return r.Read() ? new(r.GetInt32(0), r.GetInt32(1), (byte[])r[2]) : null;
    }

    public void Put(PhotoFile f, int edge, Preview preview)
    {
        using var cmd = Command("""
            INSERT OR REPLACE INTO thumbnails(path,folder,bytes,ticks,edge,width,height,png)
            VALUES ($p,$d,$b,$t,$e,$w,$h,$img)
            """, ("$p",f.FullName), ("$d",f.DirectoryName!), ("$b",f.Length), ("$t",f.LastWriteTimeUtc.Ticks),
            ("$e",edge), ("$w",preview.Width), ("$h",preview.Height), ("$img",preview.Png));
        cmd.ExecuteNonQuery();
    }

    public void Remove(string path)
    {
        using var cmd = Command("DELETE FROM thumbnails WHERE path=$p", ("$p",path));
        cmd.ExecuteNonQuery();
    }
    public void Commit() => transaction.Commit();
    public void Dispose()
    {
        transaction.Dispose();
        connection.Dispose();
    }
}
