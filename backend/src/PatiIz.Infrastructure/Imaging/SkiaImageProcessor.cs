using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Common;
using PatiIz.Domain.Media;
using SkiaSharp;

namespace PatiIz.Infrastructure.Imaging;

/// <summary>
/// Doğrulama sırası: bayt sınırı → gerçek biçim (dosya imzası) → bildirilen türle uyum → piksel sınırı → kod çözme.
/// Görsel piksel verisinden yeniden kodlandığı için EXIF/GPS dahil tüm metadata atılır;
/// EXIF yönlendirmesi kaybolmadan önce piksellere uygulanır.
/// </summary>
public sealed class SkiaImageProcessor(IOptions<ImageOptions> options) : IImageProcessor
{
    private static readonly Dictionary<SKEncodedImageFormat, string> Allowed = new()
    {
        [SKEncodedImageFormat.Jpeg] = "image/jpeg",
        [SKEncodedImageFormat.Png] = "image/png",
        [SKEncodedImageFormat.Webp] = "image/webp",
    };

    private readonly ImageOptions _options = options.Value;

    public async Task<ProcessedImage> ProcessAsync(ImageUpload upload, CancellationToken cancellationToken)
    {
        var maxMb = _options.MaxBytes / (1024 * 1024);
        if (upload.Length <= 0)
            throw new InvalidImageException("Fotoğraf dosyası boş.");
        if (upload.Length > _options.MaxBytes)
            throw new InvalidImageException($"Fotoğraf en fazla {maxMb} MB olabilir.");

        var buffer = await ReadBoundedAsync(upload.Content, _options.MaxBytes, cancellationToken)
            ?? throw new InvalidImageException($"Fotoğraf en fazla {maxMb} MB olabilir.");

        using var data = SKData.CreateCopy(buffer);
        using var codec = SKCodec.Create(data)
            ?? throw new InvalidImageException("Dosya okunabilir bir görsel değil. JPEG, PNG veya WebP yükleyin.");

        if (!Allowed.TryGetValue(codec.EncodedFormat, out var realType))
            throw new InvalidImageException("Yalnızca JPEG, PNG ve WebP fotoğraflar kabul edilir.");

        var declared = NormalizeContentType(upload.DeclaredContentType);
        if (declared is not null && declared != realType)
            throw new InvalidImageException("Dosyanın içeriği bildirilen dosya türüyle uyuşmuyor.");

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0
            || info.Width > _options.MaxDimension || info.Height > _options.MaxDimension
            || (long)info.Width * info.Height > _options.MaxPixels)
            throw new InvalidImageException("Fotoğrafın çözünürlüğü çok yüksek.");

        using var decoded = SKBitmap.Decode(codec, info.WithColorType(SKColorType.Rgba8888).WithAlphaType(SKAlphaType.Premul))
            ?? throw new InvalidImageException("Fotoğraf çözümlenemedi; dosya bozuk olabilir.");

        using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
        using var resized = ResizeIfNeeded(oriented, _options.OutputMaxDimension);
        var source = resized ?? oriented;

        using var image = SKImage.FromBitmap(source);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, _options.WebpQuality)
            ?? throw new InvalidImageException("Fotoğraf işlenemedi.");

        return new ProcessedImage(encoded.ToArray(), MediaAsset.WebpContentType, source.Width, source.Height);
    }

    private static string? NormalizeContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType) || contentType == "application/octet-stream") return null;
        var type = contentType.Split(';')[0].Trim().ToLowerInvariant();
        return type == "image/jpg" ? "image/jpeg" : type;
    }

    private static async Task<byte[]?> ReadBoundedAsync(Stream input, long maxBytes, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(chunk, ct)) > 0)
        {
            if (ms.Length + read > maxBytes) return null;
            ms.Write(chunk, 0, read);
        }
        return ms.ToArray();
    }

    private static SKBitmap? ResizeIfNeeded(SKBitmap bitmap, int maxDimension)
    {
        var longest = Math.Max(bitmap.Width, bitmap.Height);
        if (longest <= maxDimension) return null;

        var scale = (double)maxDimension / longest;
        var target = new SKImageInfo(
            Math.Max(1, (int)Math.Round(bitmap.Width * scale)),
            Math.Max(1, (int)Math.Round(bitmap.Height * scale)),
            bitmap.ColorType, bitmap.AlphaType);
        return bitmap.Resize(target, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
               ?? throw new InvalidImageException("Fotoğraf yeniden boyutlandırılamadı.");
    }

    /// <summary>EXIF yönlendirmesini piksellere uygular; çıktı her zaman TopLeft yönündedir.</summary>
    private static SKBitmap ApplyOrientation(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft) return bitmap.Copy();

        float w = bitmap.Width, h = bitmap.Height;
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (nw, nh) = swap ? (h, w) : (w, h);

        // Kaynak (x, y) -> hedef (x', y') dönüşümleri; SKMatrix(scaleX, skewX, transX, skewY, scaleY, transY, 0, 0, 1).
        var m = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, nw, 0, 1, 0, 0, 0, 1),     // yatay ayna
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, nw, 0, -1, nh, 0, 0, 1), // 180°
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, nh, 0, 0, 1),    // dikey ayna
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),         // transpoze
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, nw, 1, 0, 0, 0, 0, 1),      // 90° saat yönü
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, nw, -1, 0, nh, 0, 0, 1), // transvers
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, nh, 0, 0, 1),    // 90° saat yönü tersi
            _ => SKMatrix.Identity,
        };

        var result = new SKBitmap(new SKImageInfo((int)nw, (int)nh, bitmap.ColorType, bitmap.AlphaType));
        using var canvas = new SKCanvas(result);
        using var source = SKImage.FromBitmap(bitmap);
        canvas.SetMatrix(m);
        canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        canvas.Flush();
        return result;
    }
}
