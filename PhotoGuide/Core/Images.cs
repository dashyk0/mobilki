using SkiaSharp;
using System.Text;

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

public sealed class ImageReader : IPreviewGenerator
{
    public Preview Create(string path, int size)
    {
        using var stream = File.OpenRead(path);
        using var codec = SKCodec.Create(stream) ?? throw new InvalidDataException("Файл повреждён.");
        var info = codec.Info;
        if ((long)info.Width * info.Height > 80_000_000)
            throw new InvalidDataException("Изображение больше 80 мегапикселей.");
        var ext = Formats.Normalize(Path.GetExtension(path));
        if (!Formats.All.Contains(ext) || codec.EncodedFormat.ToString().ToUpperInvariant() != ext)
            throw new InvalidDataException("Формат не соответствует расширению.");
        using var image = new SKBitmap(info.Width, info.Height);
        if (codec.GetPixels(image.Info, image.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException("Файл повреждён или не полностью загружен.");

        bool swap = (int)codec.EncodedOrigin >= 5;
        int width = swap ? info.Height : info.Width, height = swap ? info.Width : info.Height;
        double scale = Math.Min(1, size / (double)Math.Max(width, height));
        using var thumb = new SKBitmap(Math.Max(1, (int)Math.Round(width * scale)),
            Math.Max(1, (int)Math.Round(height * scale)));
        using var canvas = new SKCanvas(thumb);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High };
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(thumb.Width / 2f, thumb.Height / 2f);
        canvas.Scale(thumb.Width / (float)width, thumb.Height / (float)height);
        // EXIF orientation describes how to rotate or mirror the stored pixel grid.
        switch (codec.EncodedOrigin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1,1); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1,-1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1,-1); break;
            case SKEncodedOrigin.RightTop: canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.RotateDegrees(90); canvas.Scale(-1,1); break;
            case SKEncodedOrigin.LeftBottom: canvas.RotateDegrees(-90); break;
        }
        canvas.DrawBitmap(image, -info.Width / 2f, -info.Height / 2f, paint);
        canvas.Flush();
        using var data = thumb.Encode(SKEncodedImageFormat.Png, 100);
        return new(width, height, data.ToArray());
    }

    public static string TextPreview(Preview preview, int columns, bool color)
    {
        using var original = SKBitmap.Decode(preview.Png);
        int rows = Math.Clamp((int)(columns * original.Height / (double)original.Width / 2), 2, 30);
        using var image = original.Resize(new SKImageInfo(columns, rows * 2), SKFilterQuality.Medium);
        var result = new StringBuilder();
        const string ramp = " .:-=+*#%@";
        for (int y = 0; y < 2 * rows; y += 2)
        {
            for (int x = 0; x < columns; x++)
            {
                var a = image.GetPixel(x,y);
                var b = image.GetPixel(x,y + 1);
                if (color) result.Append($"\x1b[38;2;{a.Red};{a.Green};{a.Blue};48;2;{b.Red};{b.Green};{b.Blue}m▀");
                else result.Append(ramp[(a.Red * 3 + a.Green * 6 + a.Blue) * 9 / 2550]);
            }
            result.AppendLine(color ? "\x1b[0m" : "");
        }
        return result.ToString();
    }
}
