using PatiIz.Domain.Cases;
using PatiIz.Domain.Sightings;

namespace PatiIz.Application.Common;

public sealed record GeoPointModel(double Latitude, double Longitude)
{
    /// <summary>NTS noktası: X = boylam, Y = enlem. Sorgunun son projeksiyonunda istemci tarafında çalışır.</summary>
    public static GeoPointModel From(NetTopologySuite.Geometries.Point point) => new(point.Y, point.X);

    public static GeoPointModel? FromNullable(NetTopologySuite.Geometries.Point? point) =>
        point is null ? null : From(point);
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
    Guid? PhotoId,
    int SightingCount,
    int PendingSightingCount,
    bool NotifyOnNewSightings,
    uint Version,
    bool ListedPublicly,
    string? ContactPhone,
    string? ContactEmail,
    long ViewCount,
    /// <summary>Açık ilan bu tarihte arşive alınır (sahip "hâlâ arıyorum" derse ertelenir).</summary>
    DateTime? ArchiveDueAtUtc,
    /// <summary>Moderatör kaldırdıysa gerekçesi (sahibe gösterilir).</summary>
    string? RemovalReason);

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
    Guid? PhotoId,
    long ViewCount,
    bool HasContact);

public sealed record PublicContactModel(string? Phone, string? Email);

/// <summary>
/// Yalnızca vaka sahibine gösterilen ihbar: tam konum ve ihbarcının (rızayla verdiği) iletişim bilgisi dahil.
/// Saklama süresi dolan alanlar null döner.
/// </summary>
public sealed record SightingModel(
    Guid Id,
    DateTime SeenAtUtc,
    GeoPointModel? Location,
    string? Note,
    SightingStatus Status,
    DateTime CreatedAtUtc,
    bool HasPhoto,
    string? ReporterContact,
    DateTime? LocationErasedAtUtc);

public sealed record MediaContent(Stream Content, string ContentType, long? Length);
