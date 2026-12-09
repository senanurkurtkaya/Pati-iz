using SkiaSharp;

namespace PatiIz.UnitTests;

public static class TestImages
{
    public const string SecretMarker = "PATIIZ-SECRET-GPS-41.0082N-28.9784E";

    public static byte[] Encode(int width, int height, SKEncodedImageFormat format, int quality = 90)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.SandyBrown);
            using var paint = new SKPaint { Color = SKColors.Black };
            canvas.DrawRect(0, 0, Math.Max(1, width / 4f), Math.Max(1, height / 4f), paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, quality);
        return data.ToArray();
    }

    /// <summary>
    /// JPEG'e EXIF (APP1) segmenti ekler: yönlendirme etiketi + sahte GPS işaretçisi.
    /// Yeniden kodlama sonrası işaretçinin çıktıda kalmaması beklenir.
    /// </summary>
    public static byte[] JpegWithExif(int width, int height, ushort orientation = 1)
    {
        var jpeg = Encode(width, height, SKEncodedImageFormat.Jpeg);
        var marker = System.Text.Encoding.ASCII.GetBytes(SecretMarker);

        var tiff = new List<byte>();
        tiff.AddRange("MM"u8.ToArray());                 // big-endian
        tiff.AddRange(new byte[] { 0x00, 0x2A });          // TIFF magic
        tiff.AddRange(new byte[] { 0, 0, 0, 8 });          // IFD0 ofseti
        tiff.AddRange(new byte[] { 0x00, 0x01 });          // 1 kayıt
        tiff.AddRange(new byte[] { 0x01, 0x12, 0x00, 0x03, 0, 0, 0, 1 }); // Orientation, SHORT, 1 adet
        tiff.AddRange(new byte[] { (byte)(orientation >> 8), (byte)orientation, 0, 0 });
        tiff.AddRange(new byte[] { 0, 0, 0, 0 });          // sonraki IFD yok
        tiff.AddRange(marker);

        var payload = "Exif\0\0"u8.ToArray().Concat(tiff).ToArray();
        var length = payload.Length + 2;
        var app1 = new byte[] { 0xFF, 0xE1, (byte)(length >> 8), (byte)length }.Concat(payload);

        return jpeg.Take(2).Concat(app1).Concat(jpeg.Skip(2)).ToArray();
    }

    public static bool Contains(byte[] haystack, string text) =>
        haystack.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(text)) >= 0;
}
