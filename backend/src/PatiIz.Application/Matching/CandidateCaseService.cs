using Microsoft.EntityFrameworkCore;
using PatiIz.Application.Abstractions;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;

namespace PatiIz.Application.Matching;

/// <summary>"Bir hayvan gördüm": gören kişinin konumu ve zamanı.</summary>
public sealed record CandidateSearch(double Latitude, double Longitude, DateTime SeenAtUtc, Species? Species, double RadiusMeters);

/// <param name="DistanceMeters">Son görülme noktasına gerçek mesafe (geography, metre). Herkese açık yanıta yuvarlanarak çıkar.</param>
/// <param name="HoursApart">Görülme ile son görülme arasındaki fark (saat; pozitif = kaybolduktan sonra görüldü).</param>
/// <param name="Score">0–100; yüksek olan daha olası.</param>
public sealed record CandidateCase(
    string PublicId, string PetName, Species Species, string AreaName, DateTime LastSeenAtUtc, Guid? PhotoId,
    double DistanceMeters, double HoursApart, int Score);

/// <summary>
/// Açık vakaları konum ve zaman yakınlığıyla sıralar.
/// 1. PostgreSQL/PostGIS: <c>ST_DWithin(geography, geography, r)</c> GiST indeksiyle yarıçap içindeki açık vakaları
///    bulur, <c>ST_Distance</c> (metre) ile sıralar ve en yakın <see cref="MaxCandidates"/> vakayı döner.
/// 2. Uygulama: mesafe ve zaman farkını tek bir skorda birleştirir (bkz. <see cref="ScoreOf"/>).
/// </summary>
public sealed class CandidateCaseService(IAppDbContext db)
{
    public const double DefaultRadiusMeters = 5_000;
    public const double MaxRadiusMeters = 20_000;
    public const int MaxCandidates = 50;

    /// <summary>Kaybolmadan bu kadar önce görülen hayvan aday sayılmaz (saat farkı / yanlış saat payı).</summary>
    public static readonly TimeSpan SeenBeforeLostTolerance = TimeSpan.FromHours(6);

    /// <summary>Bu süreden daha eski kayıplar aday listesine girmez.</summary>
    public static readonly TimeSpan MaxCaseAge = TimeSpan.FromDays(90);

    /// <summary>Skorda zaman farkının tam ceza aldığı süre.</summary>
    public static readonly TimeSpan TimeScale = TimeSpan.FromDays(3);

    public async Task<IReadOnlyList<CandidateCase>> FindAsync(CandidateSearch search, CancellationToken ct)
    {
        var radius = Math.Clamp(search.RadiusMeters, 100, MaxRadiusMeters);
        var rows = await Query(search with { RadiusMeters = radius }).ToListAsync(ct);

        return rows
            .Select(r =>
            {
                var hours = (search.SeenAtUtc - r.LastSeenAtUtc).TotalHours;
                return new CandidateCase(r.PublicId, r.PetName, r.Species, r.AreaName, r.LastSeenAtUtc, r.PhotoId,
                    r.DistanceMeters, hours, ScoreOf(r.DistanceMeters, radius, hours));
            })
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.DistanceMeters)
            .ToList();
    }

    /// <summary>Veritabanında çalışan kısım. Testler EXPLAIN çıktısını bu sorgu üzerinden doğrular.</summary>
    public IQueryable<CandidateRow> Query(CandidateSearch search)
    {
        var point = GeoLocation.Create(search.Latitude, search.Longitude);
        var latestLostAt = search.SeenAtUtc + SeenBeforeLostTolerance;
        var oldestLostAt = search.SeenAtUtc - MaxCaseAge;

        var query = db.Cases.AsNoTracking()
            .Where(c => c.Status == CaseStatus.Open
                        && c.LastSeenAtUtc <= latestLostAt
                        && c.LastSeenAtUtc >= oldestLostAt
                        && c.LastSeenLocation.IsWithinDistance(point, search.RadiusMeters));
        if (search.Species is { } species)
            query = query.Where(c => c.Species == species);

        return query
            .OrderBy(c => c.LastSeenLocation.Distance(point))
            .Take(MaxCandidates)
            .Select(c => new CandidateRow(
                c.PublicId, c.PetName, c.Species, c.AreaName, c.LastSeenAtUtc,
                db.MediaAssets.Where(m => m.CaseId == c.Id).Select(m => (Guid?)m.Id).FirstOrDefault(),
                c.LastSeenLocation.Distance(point)));
    }

    /// <summary>
    /// Mesafe (%60) ve zaman (%40) cezalarının ağırlıklı toplamından 0–100 skor. Mesafe cezası yarıçapa,
    /// zaman cezası <see cref="TimeScale"/>'e oranlanır ve 1'de kırpılır. Kaybolmadan önceki görülmeler
    /// (tolerans içinde) iki kat cezalandırılır.
    /// </summary>
    public static int ScoreOf(double distanceMeters, double radiusMeters, double hoursApart)
    {
        var distancePenalty = Math.Clamp(distanceMeters / radiusMeters, 0, 1);
        var timePenalty = Math.Clamp(Math.Abs(hoursApart) * (hoursApart < 0 ? 2 : 1) / TimeScale.TotalHours, 0, 1);
        return (int)Math.Round((1 - (0.6 * distancePenalty + 0.4 * timePenalty)) * 100, MidpointRounding.AwayFromZero);
    }
}

public sealed record CandidateRow(
    string PublicId, string PetName, Species Species, string AreaName, DateTime LastSeenAtUtc, Guid? PhotoId,
    double DistanceMeters);
