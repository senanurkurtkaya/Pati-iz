namespace PatiIz.Domain.Media;

/// <summary>
/// Nesne depolamadaki bir görselin metadata'sı. Tam olarak bir vakaya veya bir ihbara bağlıdır;
/// bu kural veritabanında CHECK kısıtıyla da korunur.
/// </summary>
public sealed class MediaAsset
{
    public const string WebpContentType = "image/webp";

    private MediaAsset() { } // EF Core

    public Guid Id { get; private set; }
    public string StorageKey { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public Guid? CaseId { get; private set; }
    public Guid? SightingId { get; private set; }

    public static string CaseKey(Guid caseId, Guid mediaId) => $"cases/{caseId:N}/{mediaId:N}.webp";
    public static string SightingKey(Guid sightingId, Guid mediaId) => $"sightings/{sightingId:N}/{mediaId:N}.webp";

    public static MediaAsset ForCase(Guid id, Guid caseId, string contentType, long sizeBytes, int width, int height, DateTime nowUtc) =>
        Create(id, CaseKey(caseId, id), contentType, sizeBytes, width, height, nowUtc, caseId, null);

    public static MediaAsset ForSighting(Guid id, Guid sightingId, string contentType, long sizeBytes, int width, int height, DateTime nowUtc) =>
        Create(id, SightingKey(sightingId, id), contentType, sizeBytes, width, height, nowUtc, null, sightingId);

    private static MediaAsset Create(
        Guid id, string key, string contentType, long sizeBytes, int width, int height, DateTime nowUtc,
        Guid? caseId, Guid? sightingId)
    {
        if (sizeBytes <= 0 || width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), "Görsel boyutları pozitif olmalı.");
        return new MediaAsset
        {
            Id = id,
            StorageKey = key,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            Width = width,
            Height = height,
            CreatedAtUtc = nowUtc,
            CaseId = caseId,
            SightingId = sightingId,
        };
    }
}
