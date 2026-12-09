namespace PatiIz.Infrastructure.Imaging;

public sealed class ImageOptions
{
    public const string SectionName = "Images";

    /// <summary>Dosya başına üst sınır (başlangıç: 5 MB).</summary>
    public long MaxBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Kod çözmeden önce kontrol edilen piksel sınırı (sıkıştırma bombalarına karşı).</summary>
    public long MaxPixels { get; set; } = 40_000_000;

    public int MaxDimension { get; set; } = 10_000;

    /// <summary>Depolanan görselin uzun kenarı bundan büyükse küçültülür.</summary>
    public int OutputMaxDimension { get; set; } = 1600;

    public int WebpQuality { get; set; } = 80;
}
