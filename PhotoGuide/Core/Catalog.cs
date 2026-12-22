namespace PhotoGuide.Core;

public sealed record ScanResult(string[] Folders, List<Photo> Photos, List<string> Warnings,
    int Hits, int Created, int Removed)
{
    public string Statistics => $"Из кэша: {Hits}    ·    Создано: {Created}    ·    Удалено: {Removed}";

    public Photo[] Filter(Session s)
    {
        var filtered = Photos.Where(p => (s.Format == "" || p.Format == s.Format)
            && (!s.StarsOnly || s.Favorites.Contains(p.Path))
            && p.Name.Contains(s.Search, StringComparison.CurrentCultureIgnoreCase));
        var ordered = s.Sort switch
        {
            SortBy.Date => filtered.OrderBy(p => p.ModifiedUtc),
            SortBy.Size => filtered.OrderBy(p => p.Bytes),
            SortBy.Format => filtered.OrderBy(p => p.Format),
            _ => filtered.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
        };
        var sorted = ordered.ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase);
        return (s.Descending ? sorted.Reverse() : sorted).ToArray();
    }
}

// Mobile document providers can supply the same metadata without a local file.
public sealed record PhotoFile(string FullName, long Length, DateTime LastWriteTimeUtc)
{
    public string Name => Path.GetFileName(FullName);
    public string Extension => Path.GetExtension(FullName);
    public string? DirectoryName => Path.GetDirectoryName(FullName);
}

public sealed class Catalog(IPreviewGenerator generator)
{
    public event EventHandler<ScanResult>? Scanned;

    public ScanResult Scan(Session session, CancellationToken token = default)
    {
        session.Validate();
        var folder = new DirectoryInfo(session.Folder);
        if (!folder.Exists) throw new DirectoryNotFoundException("Папка не найдена: " + session.Folder);
        var subfolders = folder.GetDirectories().OrderBy(d => d.Name).Select(d => d.FullName).ToArray();
        var files = folder.GetFiles().Select(f => new PhotoFile(f.FullName, f.Length, f.LastWriteTimeUtc));
        return ScanIndex(session,subfolders,files,token);
    }

    public ScanResult ScanIndex(Session session, string[] subfolders, IEnumerable<PhotoFile> files,
        CancellationToken token = default)
    {
        session.Validate();
        var photos = new List<Photo>();
        var warnings = new List<string>();
        using var db = new ThumbnailStore(Profile.Database);
        var stale = db.Paths(session.Folder);
        int hits = 0, created = 0;
        foreach (var f in files)
        {
            token.ThrowIfCancellationRequested();
            if (f.Name == ".gitkeep") continue;
            var format = Formats.Normalize(f.Extension);
            if (!session.Enabled.Contains(format))
            {
                warnings.Add(f.Name + (Formats.All.Contains(format) ? " — формат отключён" : " — формат не поддерживается"));
                continue;
            }
            try
            {
                var preview = db.Get(f, session.Size);
                if (preview == null)
                {
                    preview = generator.Create(f.FullName, session.Size);
                    db.Put(f, session.Size, preview);
                    created++;
                }
                else hits++;
                photos.Add(new(f.FullName, f.Length, f.LastWriteTimeUtc, format, preview));
                stale.Remove(f.FullName);
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or Microsoft.Data.Sqlite.SqliteException or OutOfMemoryException))
            {
                warnings.Add($"{f.Name} — " + (ex is InvalidDataException ? ex.Message : "файл повреждён или недоступен"));
            }
        }
        foreach (string old in stale) db.Remove(old);
        db.Commit();
        var result = new ScanResult(subfolders, photos, warnings, hits, created, stale.Count);
        Scanned?.Invoke(this, result);
        return result;
    }

    public static void Copy(Photo photo, string destination, bool confirmed)
    {
        if (confirmed) File.Copy(photo.Path, Path.Combine(destination, photo.Name), false);
    }
    public static void Delete(Photo photo, bool confirmed)
    {
        if (confirmed) File.Delete(photo.Path);
    }
}
