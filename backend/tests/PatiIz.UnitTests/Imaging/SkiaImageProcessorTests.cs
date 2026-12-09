using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Common;
using PatiIz.Infrastructure.Imaging;
using SkiaSharp;

namespace PatiIz.UnitTests.Imaging;

public sealed class SkiaImageProcessorTests
{
    private static SkiaImageProcessor Processor(Action<ImageOptions>? configure = null)
    {
        var options = new ImageOptions();
        configure?.Invoke(options);
        return new SkiaImageProcessor(Options.Create(options));
    }

    private static Task<ProcessedImage> Process(byte[] bytes, string? type, SkiaImageProcessor? p = null) =>
        (p ?? Processor()).ProcessAsync(new ImageUpload(new MemoryStream(bytes), bytes.Length, type), CancellationToken.None);

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Png, "image/png")]
    [InlineData(SKEncodedImageFormat.Webp, "image/webp")]
    public async Task Accepts_jpeg_png_webp_and_reencodes_to_webp(SKEncodedImageFormat format, string type)
    {
        var result = await Process(TestImages.Encode(64, 48, format), type);

        Assert.Equal("image/webp", result.ContentType);
        Assert.Equal((64, 48), (result.Width, result.Height));
        Assert.Equal("RIFF"u8.ToArray(), result.Bytes[..4]);
        Assert.Equal("WEBP"u8.ToArray(), result.Bytes[8..12]);
    }

    [Fact]
    public async Task Strips_exif_and_gps_metadata()
    {
        var input = TestImages.JpegWithExif(80, 40);
        Assert.True(TestImages.Contains(input, TestImages.SecretMarker));

        var result = await Process(input, "image/jpeg");

        Assert.False(TestImages.Contains(result.Bytes, TestImages.SecretMarker));
        Assert.False(TestImages.Contains(result.Bytes, "EXIF"));
        Assert.False(TestImages.Contains(result.Bytes, "Exif"));
    }

    [Fact]
    public async Task Applies_exif_orientation_before_stripping_it()
    {
        // Orientation 6 = 90° döndürülerek gösterilmeli: 80x40 → 40x80.
        var result = await Process(TestImages.JpegWithExif(80, 40, orientation: 6), "image/jpeg");
        Assert.Equal((40, 80), (result.Width, result.Height));
    }

    [Fact]
    public async Task Rejects_non_image_content_even_with_image_content_type()
    {
        var ex = await Assert.ThrowsAsync<InvalidImageException>(() =>
            Process("bu bir fotoğraf değil"u8.ToArray(), "image/jpeg"));
        Assert.Contains("görsel", ex.Message);
    }

    [Fact]
    public async Task Rejects_unsupported_real_format()
    {
        var gif = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
        await Assert.ThrowsAsync<InvalidImageException>(() => Process(gif, "image/gif"));
    }

    [Fact]
    public async Task Rejects_declared_type_that_does_not_match_content()
    {
        var png = TestImages.Encode(10, 10, SKEncodedImageFormat.Png);
        await Assert.ThrowsAsync<InvalidImageException>(() => Process(png, "image/jpeg"));
    }

    [Fact]
    public async Task Rejects_files_over_byte_limit()
    {
        var png = TestImages.Encode(10, 10, SKEncodedImageFormat.Png);
        await Assert.ThrowsAsync<InvalidImageException>(() =>
            Process(png, "image/png", Processor(o => o.MaxBytes = png.Length - 1)));
    }

    [Fact]
    public async Task Rejects_images_over_pixel_limit_before_decoding()
    {
        var png = TestImages.Encode(200, 200, SKEncodedImageFormat.Png);
        await Assert.ThrowsAsync<InvalidImageException>(() =>
            Process(png, "image/png", Processor(o => o.MaxPixels = 100 * 100)));
    }

    [Fact]
    public async Task Downscales_large_images()
    {
        var result = await Process(TestImages.Encode(400, 200, SKEncodedImageFormat.Png), "image/png",
            Processor(o => o.OutputMaxDimension = 100));
        Assert.Equal((100, 50), (result.Width, result.Height));
    }
}
