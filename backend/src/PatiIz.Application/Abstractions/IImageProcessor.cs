namespace PatiIz.Application.Abstractions;

/// <summary>
/// Yüklenen görseli doğrular (boyut, gerçek biçim, piksel sınırı) ve
/// metadata'sı (EXIF/GPS) temizlenmiş WebP olarak yeniden kodlar.
/// Geçersiz girdide <see cref="Common.InvalidImageException"/> fırlatır.
/// </summary>
public interface IImageProcessor
{
    Task<ProcessedImage> ProcessAsync(ImageUpload upload, CancellationToken cancellationToken);
}

/// <param name="Content">Ham dosya akışı.</param>
/// <param name="Length">İstemcinin bildirdiği bayt sayısı.</param>
/// <param name="DeclaredContentType">İstemcinin bildirdiği MIME türü; gerçek biçimle karşılaştırılır.</param>
public sealed record ImageUpload(Stream Content, long Length, string? DeclaredContentType);

public sealed record ProcessedImage(byte[] Bytes, string ContentType, int Width, int Height);
