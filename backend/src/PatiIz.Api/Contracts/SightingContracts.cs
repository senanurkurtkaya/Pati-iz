using System.ComponentModel.DataAnnotations;
using PatiIz.Application.Common;
using PatiIz.Domain.Sightings;

namespace PatiIz.Api.Contracts;

/// <summary>multipart/form-data: anonim ihbar + isteğe bağlı tek fotoğraf. İletişim bilgisi istenmez.</summary>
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

    public IFormFile? Photo { get; init; }
}

public sealed record SubmitSightingResponse(Guid Id, DateTime CreatedAtUtc);

public sealed record ChangeSightingStatusRequest([Required] SightingStatus? Status);

/// <summary>Yalnızca vaka sahibine dönen ihbar (tam konum dahil).</summary>
public sealed record SightingResponse(
    Guid Id,
    DateTime SeenAtUtc,
    GeoPointResponse Location,
    string? Note,
    SightingStatus Status,
    DateTime CreatedAtUtc,
    string? PhotoUrl);

public static class SightingMappings
{
    public static SightingResponse ToResponse(this SightingModel m, Guid caseId) => new(
        m.Id, m.SeenAtUtc, new GeoPointResponse(m.Location.Latitude, m.Location.Longitude), m.Note, m.Status,
        m.CreatedAtUtc, m.HasPhoto ? $"/api/cases/{caseId}/sightings/{m.Id}/photo" : null);
}
