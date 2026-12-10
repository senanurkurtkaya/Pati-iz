using System.ComponentModel.DataAnnotations;
using PatiIz.Application.Matching;
using PatiIz.Domain.Cases;

namespace PatiIz.Api.Contracts;

/// <summary>"Bir hayvan gördüm" araması (query string).</summary>
public sealed class CandidateSearchQuery
{
    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-90, 90)] public double? Latitude { get; init; }
    [Required(ErrorMessage = "Haritadan konum seçin."), Range(-180, 180)] public double? Longitude { get; init; }
    [Required(ErrorMessage = "Görülme zamanı zorunlu.")] public DateTimeOffset? SeenAt { get; init; }
    public Species? Species { get; init; }
    [Range(0.1, 20, ErrorMessage = "Arama yarıçapı 0,1 ile 20 km arasında olmalı.")] public double? RadiusKm { get; init; }
}

/// <summary>
/// Aday vaka. Tam konum ve gerçek mesafe dönmez: mesafe 0,5 km'ye yuvarlanır (en az 0,5 km), böylece
/// farklı noktalardan yapılan aramalarla son görülme yeri üçgenlenemez. Sıralama ise sunucuda gerçek mesafeyle yapılır.
/// </summary>
public sealed record CandidateCaseResponse(
    string PublicId,
    string PetName,
    Species Species,
    string AreaName,
    DateTime LastSeenAtUtc,
    string? PhotoUrl,
    double ApproximateDistanceKm,
    int HoursApart,
    int Score);

public static class MatchingMapping
{
    public static double ApproximateKm(double meters) => Math.Max(0.5, Math.Round(meters / 500, MidpointRounding.AwayFromZero) * 0.5);

    public static CandidateCaseResponse ToResponse(this CandidateCase c) => new(
        c.PublicId, c.PetName, c.Species, c.AreaName, c.LastSeenAtUtc,
        c.PhotoId is { } photoId ? CaseMappings.PublicPhotoUrl(c.PublicId, photoId) : null,
        ApproximateKm(c.DistanceMeters), (int)Math.Round(c.HoursApart), c.Score);
}
