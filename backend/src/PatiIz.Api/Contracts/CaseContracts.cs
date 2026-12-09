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
}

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
    int PendingSightingCount);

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
    string? PhotoUrl);

public static class CaseMappings
{
    public static string PublicPhotoUrl(string publicId) => $"/api/public/cases/{publicId}/photo";

    public static OwnerCaseResponse ToResponse(this OwnerCaseModel m) => new(
        m.Id, m.PublicId, m.PetName, m.Species, m.Description, m.LastSeenAtUtc,
        new GeoPointResponse(m.LastSeenLocation.Latitude, m.LastSeenLocation.Longitude),
        m.AreaName, m.Status, m.CreatedAtUtc, m.ClosedAtUtc,
        m.HasPhoto ? PublicPhotoUrl(m.PublicId) : null,
        m.SightingCount, m.PendingSightingCount);

    public static PublicCaseResponse ToResponse(this PublicCaseModel m) => new(
        m.PublicId, m.PetName, m.Species, m.Description, m.LastSeenAtUtc, m.AreaName,
        new GeoPointResponse(m.ApproximateLocation.Latitude, m.ApproximateLocation.Longitude),
        m.ApproximateRadiusMeters, m.Status, m.ClosedAtUtc,
        m.Status == CaseStatus.Open,
        m.HasPhoto ? PublicPhotoUrl(m.PublicId) : null);
}
