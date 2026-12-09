using PatiIz.Domain.Cases;
using PatiIz.Domain.Sightings;

namespace PatiIz.Application.Common;

public sealed record GeoPointModel(double Latitude, double Longitude)
{
    /// <summary>NTS noktası: X = boylam, Y = enlem. Sorgunun son projeksiyonunda istemci tarafında çalışır.</summary>
    public static GeoPointModel From(NetTopologySuite.Geometries.Point point) => new(point.Y, point.X);
}

/// <summary>Sahibin panelinde görünen vaka.</summary>
public sealed record OwnerCaseModel(
    Guid Id,
    string PublicId,
    string PetName,
    Species Species,
    string? Description,
    DateTime LastSeenAtUtc,
    GeoPointModel LastSeenLocation,
    string AreaName,
    CaseStatus Status,
    DateTime CreatedAtUtc,
    DateTime? ClosedAtUtc,
    bool HasPhoto,
    int SightingCount,
    int PendingSightingCount);

/// <summary>
/// Herkese açık vaka görünümü. Bilerek OwnerId, e-posta, tam konum ve ihbar bilgisi içermez.
/// </summary>
public sealed record PublicCaseModel(
    string PublicId,
    string PetName,
    Species Species,
    string? Description,
    DateTime LastSeenAtUtc,
    string AreaName,
    GeoPointModel ApproximateLocation,
    int ApproximateRadiusMeters,
    CaseStatus Status,
    DateTime? ClosedAtUtc,
    bool HasPhoto);

/// <summary>Yalnızca vaka sahibine gösterilen ihbar (tam konum dahil).</summary>
public sealed record SightingModel(
    Guid Id,
    DateTime SeenAtUtc,
    GeoPointModel Location,
    string? Note,
    SightingStatus Status,
    DateTime CreatedAtUtc,
    bool HasPhoto);

public sealed record MediaContent(Stream Content, string ContentType, long? Length);
