using System.ComponentModel.DataAnnotations;
using PatiIz.Application.Common;
using PatiIz.Domain.Sightings;

namespace PatiIz.Api.Contracts;

/// <summary>
/// multipart/form-data: anonim ihbar + isteğe bağlı tek fotoğraf.
/// İletişim bilgisi isteğe bağlıdır ve yalnız açık rızayla (<see cref="ContactConsent"/>) kabul edilir.
/// </summary>
public sealed class SubmitSightingForm
{
    [Required(ErrorMessage = "Görülme zamanı zorunlu.")]
    public DateTimeOffset? SeenAt { get; init; }

    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-90, 90)]
    public double? Latitude { get; init; }

    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-180, 180)]
    public double? Longitude { get; init; }

    [MaxLength(Sighting.NoteMaxLength)]
    public string? Note { get; init; }

    /// <summary>Telefon veya e-posta. Yalnız ilan sahibine gösterilir; public uçlarda hiç dönmez.</summary>
    [MaxLength(Sighting.ReporterContactMaxLength, ErrorMessage = "İletişim bilgisi en fazla 120 karakter olabilir.")]
    public string? Contact { get; init; }

    public bool ContactConsent { get; init; }

    public IFormFile? Photo { get; init; }
}

public sealed record SubmitSightingResponse(Guid Id, DateTime CreatedAtUtc);

public sealed record ChangeSightingStatusRequest([Required] SightingStatus? Status);

/// <summary>
/// Yalnızca vaka sahibine dönen ihbar: tam konum ve rızayla verilmiş iletişim bilgisi dahil.
/// Saklama süresi dolduğunda konum ve iletişim bilgisi null olur.
/// </summary>
public sealed record SightingResponse(
    Guid Id,
    DateTime SeenAtUtc,
    GeoPointResponse? Location,
    string? Note,
    SightingStatus Status,
    DateTime CreatedAtUtc,
    string? PhotoUrl,
    string? ReporterContact,
    DateTime? LocationErasedAtUtc);

public static class SightingMappings
{
    public static SightingResponse ToResponse(this SightingModel m, Guid caseId) => new(
        m.Id, m.SeenAtUtc,
        m.Location is null ? null : new GeoPointResponse(m.Location.Latitude, m.Location.Longitude),
        m.Note, m.Status, m.CreatedAtUtc,
        m.HasPhoto ? $"/api/cases/{caseId}/sightings/{m.Id}/photo" : null,
        m.ReporterContact, m.LocationErasedAtUtc);
}
