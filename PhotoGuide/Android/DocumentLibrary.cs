using Android.Provider;
using PhotoGuide.Core;
using Session = PhotoGuide.Core.Session;
using Doc = Android.Provider.DocumentsContract.Document;

namespace PhotoGuide.Mobile;

// The system grants read access to one chosen tree. Original photos stay with the provider.
public sealed class DocumentLibrary(ContentResolver resolver) : IPreviewGenerator
{
    private readonly Dictionary<string, Uri> documents = [];
    public static string Root(string tree) => "/Файлы/" + Uri.Encode(tree);

    private sealed record Entry(string Name,string Id,bool Folder,long Bytes,long Modified);

    private IEnumerable<Entry> Children(Uri tree,string id)
    {
        var children = DocumentsContract.BuildChildDocumentsUriUsingTree(tree,id)!;
        string[] columns = [Doc.ColumnDisplayName, Doc.ColumnDocumentId,Doc.ColumnMimeType,Doc.ColumnSize,Doc.ColumnLastModified];
        using var cursor = resolver.Query(children,columns,null,null,null)
            ?? throw new IOException("Папка недоступна. Выберите её заново.");
        while (cursor.MoveToNext())
        {
            var name = cursor.GetString(0);
            if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.Contains('/')) continue;
            yield return new(name,cursor.GetString(1)!,cursor.GetString(2) == Doc.MimeTypeDir,
                cursor.GetLong(3),cursor.GetLong(4));
        }
    }

    public ScanResult Scan(Session state)
    {
        var catalog = new Catalog(this);
        if (state.AndroidTree == null)
        {
            var folder = Path.GetFullPath(state.Folder);
            if (folder != Profile.Demo && !folder.StartsWith(Profile.Demo + "/",StringComparison.Ordinal))
                throw new IOException("Для доступа к папке воспользуйтесь кнопкой «Папка».");
            return catalog.Scan(state);
        }
        string root = Root(state.AndroidTree);
        var tree = Uri.Parse(state.AndroidTree)!;
        if (tree.Scheme != "content" || (state.Folder != root && !state.Folder.StartsWith(root + "/",StringComparison.Ordinal)))
            throw new IOException("Неверная ссылка на папку.");
        string id = DocumentsContract.GetTreeDocumentId(tree)!;
        foreach (var part in state.Folder[root.Length..].Split('/',StringSplitOptions.RemoveEmptyEntries))
        {
            id = Children(tree,id).FirstOrDefault(c => c.Folder && c.Name == part)?.Id
                ?? throw new DirectoryNotFoundException("Папка не найдена.");
        }
        var folders = new List<string>();
        var files = new List<PhotoFile>();
        foreach (var item in Children(tree,id))
        {
            var path = Path.Combine(state.Folder,item.Name);
            if (item.Folder) { folders.Add(path); continue; }
            documents[path] = DocumentsContract.BuildDocumentUriUsingTree(tree,item.Id)!;
            var modified = item.Modified > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(item.Modified).UtcDateTime : DateTime.UtcNow;
            files.Add(new(path,item.Bytes,modified));
        }
        return catalog.ScanIndex(state,folders.Order().ToArray(),files);
    }

    private Stream Read(string path)
    {
        if (documents.TryGetValue(path,out var address))
            return resolver.OpenInputStream(address) ?? throw new IOException("Нет доступа.");
        if (Path.GetFullPath(path).StartsWith(Profile.Demo + "/",StringComparison.Ordinal))
            return File.OpenRead(path);
        throw new IOException("Нет доступа.");
    }

    public Preview Create(string path,int size)
    {
        using var options = new BitmapFactory.Options { InJustDecodeBounds = true };
        using (var header = Read(path)) BitmapFactory.DecodeStream(header,null,options);
        int width = options.OutWidth, height = options.OutHeight;
        if (width <= 0 || height <= 0) throw new InvalidDataException("Повреждённый файл");
        string mime = Formats.Normalize(options.OutMimeType?.Split('/').LastOrDefault() ?? "");
        if (mime != Formats.Normalize(Path.GetExtension(path))) throw new InvalidDataException("Неверный формат");
        int sample = 1;
        while (Math.Max(width,height) / sample > size * 2) sample *= 2;
        options.InSampleSize = sample;
        options.InJustDecodeBounds = false;
        using var source = Read(path);
        using var image = BitmapFactory.DecodeStream(source,null,options) ?? throw new InvalidDataException("Ошибка чтения");
        int angle = 0;
        if (mime == "JPEG")
        {
            using var metadata = Read(path);
            using var exif = new global::Android.Media.ExifInterface(metadata);
            angle = exif.GetAttributeInt(global::Android.Media.ExifInterface.TagOrientation,1) switch
            {
                6 => 90, 8 => 270, 3 => 180, _ => 0
            };
        }
        float scale = Math.Min(1f,size / (float)Math.Max(image.Width,image.Height));
        using var matrix = new Matrix();
        matrix.PostScale(scale,scale);
        matrix.PostRotate(angle);
        using var resized = Bitmap.CreateBitmap(image,0,0,image.Width,image.Height,matrix,true)!;
        using var buffer = new MemoryStream();
        resized.Compress(Bitmap.CompressFormat.Png!,100,buffer);
        if (angle is 90 or 270) (width,height) = (height,width);
        return new(width,height,buffer.ToArray());
    }
}
