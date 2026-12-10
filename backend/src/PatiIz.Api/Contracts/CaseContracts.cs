using PatiIz.Application.Cases;
using System.ComponentModel.DataAnnotations;
using PatiIz.Application.Common;
using PatiIz.Domain.Cases;

namespace PatiIz.Api.Contracts;

/// <summary>multipart/form-data: vaka alanları + isteğe bağlı tek ilan fotoğrafı.</summary>
public sealed class CreateCaseForm
{
    [Required(ErrorMessage = "Hayvanın adı zorunlu."), MaxLength(SearchCase.PetNameMaxLength)]
    public string PetName { get; init; } = "";

    [Required(ErrorMessage = "Tür seçin.")]
    public Species? Species { get; init; }

    [MaxLength(SearchCase.DescriptionMaxLength)]
    public string? Description { get; init; }

    /// <summary>ISO 8601, saat dilimi bilgisiyle (ör. 2026-12-10T08:30:00+03:00 veya ...Z).</summary>
    [Required(ErrorMessage = "Son görülme zamanı zorunlu.")]
    public DateTimeOffset? LastSeenAt { get; init; }

    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-90, 90)]
    public double? Latitude { get; init; }

    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-180, 180)]
    public double? Longitude { get; init; }

    [Required(ErrorMessage = "Semt veya mahalle zorunlu."), MaxLength(SearchCase.AreaNameMaxLength)]
    public string AreaName { get; init; } = "";

    public IFormFile? Photo { get; init; }

    /// <summary>Herkese açık "Kayıp ilanları" listesinde gösterilsin mi? Gönderilmezse evet.</summary>
    public bool? ListedPublicly { get; init; }

    [MaxLength(32)]
    public string? ContactPhone { get; init; }

    [MaxLength(SearchCase.ContactEmailMaxLength)]
    public string? ContactEmail { get; init; }

    /// <summary>İletişim bilgisinin ilanda herkese gösterilmesine açık rıza (KVKK m.5/1).</summary>
    public bool ContactConsent { get; init; }
}

public sealed record SetListingRequest([Required] bool? ListedPublicly);

/// <summary>İkisi de boşsa iletişim bilgisi ve rıza silinir.</summary>
public sealed record SetContactRequest(
    [MaxLength(32)] string? Phone,
    [MaxLength(SearchCase.ContactEmailMaxLength)] string? Email,
    bool Consent);

public sealed record PublicContactResponse(string? Phone, string? Email);

public sealed record ChangeCaseStatusRequest([Required] CaseStatus? Status);

public sealed record GeoPointResponse(double Latitude, double Longitude);

public sealed record OwnerCaseResponse(
    Guid Id,
    string PublicId,
    string PetName,
    Species Species,
    string? Description,
    DateTime LastSeenAtUtc,
    GeoPointResponse LastSeenLocation,
    string AreaName,
    CaseStatus Status,
    DateTime CreatedAtUtc,
    DateTime? ClosedAtUtc,
    string? PhotoUrl,
    int SightingCount,
    int PendingSightingCount,
    bool NotifyOnNewSightings,
    uint Version,
    bool ListedPublicly,
    string? ContactPhone,
    string? ContactEmail,
    long ViewCount,
    DateTime? ArchiveDueAtUtc,
    string? RemovalReason);

/// <summary>Açık vakanın metin ve konum güncellemesi. <see cref="Version"/> düzenlemeye başlarken alınan sürümdür.</summary>
public sealed record UpdateCaseRequest(
    [Required(ErrorMessage = "Hayvanın adı zorunlu."), MaxLength(SearchCase.PetNameMaxLength)] string PetName,
    [MaxLength(SearchCase.DescriptionMaxLength)] string? Description,
    [Required(ErrorMessage = "Son görülme zamanı zorunlu.")] DateTimeOffset? LastSeenAt,
    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-90, 90)] double? Latitude,
    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-180, 180)] double? Longitude,
    [Required(ErrorMessage = "Semt veya mahalle zorunlu."), MaxLength(SearchCase.AreaNameMaxLength)] string AreaName,
    [Required] uint? Version);

public sealed record SetNotificationsRequest([Required] bool? Enabled);

/// <summary>multipart/form-data: yeni ilan fotoğrafı.</summary>
public sealed class ReplacePhotoForm
{
    [Required(ErrorMessage = "Fotoğraf seçin.")]
    public IFormFile? Photo { get; init; }
}

/// <summary>Herkese açık vaka. OwnerId, e-posta, tam konum ve ihbarlar bilerek yok.</summary>
public sealed record PublicCaseResponse(
    string PublicId,
    string PetName,
    Species Species,
    string? Description,
    DateTime LastSeenAtUtc,
    string AreaName,
    GeoPointResponse ApproximateLocation,
    int ApproximateRadiusMeters,
    CaseStatus Status,
    DateTime? ClosedAtUtc,
    bool AcceptsSightings,
    string? PhotoUrl,
    long ViewCount,
    bool HasContact);

public static class CaseMappings
{
    /// <summary>Sürüm parametresi fotoğraf değişince önbelleği (public, max-age=300) atlatır.</summary>
    public static string PublicPhotoUrl(string publicId, Guid photoId) => $"/api/public/cases/{publicId}/photo?v={photoId:N}";

    public static OwnerCaseResponse ToResponse(this OwnerCaseModel m) => new(
        m.Id, m.PublicId, m.PetName, m.Species, m.Description, m.LastSeenAtUtc,
        new GeoPointResponse(m.LastSeenLocation.Latitude, m.LastSeenLocation.Longitude),
        m.AreaName, m.Status, m.CreatedAtUtc, m.ClosedAtUtc,
        m.PhotoId is { } photoId ? PublicPhotoUrl(m.PublicId, photoId) : null,
        m.SightingCount, m.PendingSightingCount, m.NotifyOnNewSightings, m.Version,
        m.ListedPublicly, m.ContactPhone, m.ContactEmail, m.ViewCount, m.ArchiveDueAtUtc, m.RemovalReason);

    public static PublicCaseResponse ToResponse(this PublicCaseModel m) => new(
        m.PublicId, m.PetName, m.Species, m.Description, m.LastSeenAtUtc, m.AreaName,
        new GeoPointResponse(m.ApproximateLocation.Latitude, m.ApproximateLocation.Longitude),
        m.ApproximateRadiusMeters, m.Status, m.ClosedAtUtc,
        m.Status == CaseStatus.Open,
        m.PhotoId is { } photoId ? PublicPhotoUrl(m.PublicId, photoId) : null,
        m.ViewCount, m.HasContact);
}

/// <summary>İlan kartı: konum yok, yalnızca sahibin yazdığı semt/mahalle adı.</summary>
public sealed record PublicCaseCardResponse(
    string PublicId,
    string PetName,
    Species Species,
    string AreaName,
    DateTime LastSeenAtUtc,
    DateTime CreatedAtUtc,
    string? PhotoUrl,
    long ViewCount);

/// <param name="NextCursor">Sonraki sayfa için `cursor`; son sayfada null.</param>
public sealed record PublicCaseListResponse(IReadOnlyList<PublicCaseCardResponse> Items, string? NextCursor);

public static class PublicCaseListMappings
{
    public static PublicCaseCardResponse ToResponse(this PublicCaseCard c) => new(
        c.PublicId, c.PetName, c.Species, c.AreaName, c.LastSeenAtUtc, c.CreatedAtUtc,
        c.PhotoId is { } photoId ? CaseMappings.PublicPhotoUrl(c.PublicId, photoId) : null,
        c.ViewCount);
}

public sealed record SubmitReportRequest(
    [Required(ErrorMessage = "Bir bildirim nedeni seçin.")] PatiIz.Domain.Moderation.ReportReason? Reason,
    [MaxLength(PatiIz.Domain.Moderation.CaseReport.NoteMaxLength)] string? Note);
