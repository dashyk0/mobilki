namespace PhotoGuide.Core;

public sealed record Preview(int Width, int Height, byte[] Png);
public sealed record Photo(string Path, long Bytes, DateTime ModifiedUtc, string Format, Preview Thumbnail)
{
    public string Name => System.IO.Path.GetFileName(Path);
    public string Resolution => $"{Thumbnail.Width} × {Thumbnail.Height}";
    public string Size => Bytes switch
    {
        >= 1048576 => $"{Bytes / 1048576d:0.##} МБ",
        >= 1024 => $"{Bytes / 1024d:0.#} КБ",
        _ => $"{Bytes} Б"
    };
    public string Details => $"{Resolution}   ·   {Format}   ·   {Size}   ·   {ModifiedUtc.ToLocalTime():dd.MM.yyyy HH:mm}";
}

public interface IPreviewGenerator
{
    Preview Create(string path, int size);
}
