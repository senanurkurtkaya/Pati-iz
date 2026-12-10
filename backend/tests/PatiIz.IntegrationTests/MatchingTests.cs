using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using PatiIz.Api.Contracts;
using PatiIz.Application.Matching;
using PatiIz.Domain.Cases;
using PatiIz.Infrastructure.Persistence;
using PatiIz.IntegrationTests.Infrastructure;

namespace PatiIz.IntegrationTests;

/// <summary>"Bir hayvan gördüm" araması: PostGIS ST_DWithin/ST_Distance (geography, metre) ve zaman yakınlığı.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class MatchingTests(ContainersFixture containers) : IAsyncLifetime
{
    // Enlemde 1 derece ≈ 111 km. Her test başka testlerin vakalarından uzak, kendine ait bir bölgede çalışır.
    private const double MetersPerDegreeLatitude = 111_000;
    private readonly double _lat = 37 + Random.Shared.NextDouble() * 3;
    private readonly double _lon = 30 + Random.Shared.NextDouble() * 10;
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private double North(double meters) => _lat + meters / MetersPerDegreeLatitude;

    private async Task<OwnerCaseResponse> CaseAsync(ApiClient owner, string name, double lat, double? lon = null,
        string species = "Cat", double hoursAgo = 2) =>
        await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(petName: name, latitude: lat,
            longitude: lon ?? _lon, species: species, lastSeenAt: _factory.Clock.GetUtcNow().AddHours(-hoursAgo)));

    private string SearchUrl(string? species = null, double? radiusKm = null) =>
        string.Create(CultureInfo.InvariantCulture,
            $"/api/public/candidate-cases?latitude={_lat}&longitude={_lon}&seenAt={Uri.EscapeDataString(_factory.Clock.GetUtcNow().ToString("O"))}")
        + (species is null ? "" : $"&species={species}")
        + (radiusKm is null ? "" : string.Create(CultureInfo.InvariantCulture, $"&radiusKm={radiusKm}"));

    [Fact]
    public async Task Distances_are_metres_on_the_spheroid_and_only_open_nearby_cases_match()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var near = await CaseAsync(owner, "Bir", North(1_000));
        var far = await CaseAsync(owner, "Uc", North(3_000));
        await CaseAsync(owner, "Yedi", North(7_000)); // 5 km varsayılan yarıçapın dışında
        await CaseAsync(owner, "Kopek", North(1_000), species: "Dog");
        var closed = await CaseAsync(owner, "Kapali", North(500));
        Assert.Equal(HttpStatusCode.OK, (await owner.Http.PatchAsJsonAsync($"/api/cases/{closed.Id}/status",
            new ChangeCaseStatusRequest(CaseStatus.Closed), ApiClient.Json)).StatusCode);

        // Servis: gerçek mesafe metre cinsinden (derece olsaydı ~0,009 dönerdi).
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<CandidateCaseService>();
            var found = await service.FindAsync(new CandidateSearch(_lat, _lon, _factory.Clock.GetUtcNow().UtcDateTime,
                Species.Cat, CandidateCaseService.DefaultRadiusMeters), CancellationToken.None);

            Assert.Equal([near.PublicId, far.PublicId], found.Select(c => c.PublicId));
            Assert.InRange(found[0].DistanceMeters, 990, 1_010);
            Assert.InRange(found[1].DistanceMeters, 2_970, 3_030);
        }

        // Herkese açık uç nokta: mesafe yalnızca 0,5 km'ye yuvarlanmış.
        var anonymous = await ApiClient.CreateAsync(_factory);
        var results = await ApiClient.ReadAsync<List<CandidateCaseResponse>>(await anonymous.Http.GetAsync(SearchUrl("Cat")));
        Assert.Equal([near.PublicId, far.PublicId], results.Select(r => r.PublicId));
        Assert.Equal([1.0, 3.0], results.Select(r => r.ApproximateDistanceKm));
        Assert.All(results, r => Assert.Equal(2, r.HoursApart));

        // Tür filtresi olmadan köpek de gelir; geniş yarıçapla 7 km'deki vaka da.
        var all = await ApiClient.ReadAsync<List<CandidateCaseResponse>>(await anonymous.Http.GetAsync(SearchUrl(radiusKm: 10)));
        Assert.Equal(4, all.Count);
        Assert.DoesNotContain(all, r => r.PublicId == closed.PublicId);
    }

    [Fact]
    public async Task Time_proximity_breaks_ties_between_equally_distant_cases()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var old = await CaseAsync(owner, "Eski", North(1_000), hoursAgo: 60);
        var recent = await CaseAsync(owner, "Yeni", North(-1_000), hoursAgo: 3);

        var anonymous = await ApiClient.CreateAsync(_factory);
        var results = await ApiClient.ReadAsync<List<CandidateCaseResponse>>(await anonymous.Http.GetAsync(SearchUrl()));

        Assert.Equal([recent.PublicId, old.PublicId], results.Select(r => r.PublicId));
        Assert.True(results[0].Score > results[1].Score);
    }

    [Fact]
    public async Task Search_validates_input()
    {
        var anonymous = await ApiClient.CreateAsync(_factory);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.Http.GetAsync("/api/public/candidate-cases?latitude=41&longitude=29")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.Http.GetAsync(SearchUrl(radiusKm: 50))).StatusCode);
        var future = Uri.EscapeDataString(_factory.Clock.GetUtcNow().AddDays(1).ToString("O"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.Http.GetAsync($"/api/public/candidate-cases?latitude=41&longitude=29&seenAt={future}")).StatusCode);
    }

    /// <summary>
    /// Planlayıcının GiST indeksini kendiliğinden seçtiğini kanıtlar. Test tablosu küçük olduğundan, aynı
    /// transaction'da Türkiye geneline yayılmış 5.000 açık ilan eklenir ve istatistik güncellenir (ANALYZE);
    /// planlayıcı ayarlarına dokunulmaz. Transaction geri alınır, veri kalıcı olmaz.
    /// ST_DWithin yerine ST_Distance &lt; r yazılsaydı indeks kullanılamaz, plan tüm tabloyu tarardı.
    /// </summary>
    [Fact]
    public async Task Candidate_query_uses_the_gist_index()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<CandidateCaseService>();
        var query = service.Query(new CandidateSearch(_lat, _lon, _factory.Clock.GetUtcNow().UtcDateTime, Species.Cat, 5_000));

        await using var command = query.CreateDbCommand();
        Assert.Contains("ST_DWithin", command.CommandText);
        Assert.Contains("ST_Distance", command.CommandText);

        await db.Database.OpenConnectionAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO search_cases (id, public_id, pet_name, species, last_seen_at_utc, last_seen_location,
                                      area_name, status, created_at_utc, owner_sub)
            SELECT gen_random_uuid(), 'g' || lpad(i::text, 13, '0'), 'Plan', 'Cat', now() - interval '1 day',
                   ST_SetSRID(ST_MakePoint(26 + (i * 7919 % 19000) / 1000.0, 36 + (i * 104729 % 6000) / 1000.0), 4326)::geography,
                   'Plan testi', 'Open', now(), 'explain-test'
            FROM generate_series(1, 5000) AS i;
            ANALYZE search_cases;
            """);
        command.Transaction = tx.GetDbTransaction();
        command.CommandText = "EXPLAIN " + command.CommandText;

        var plan = new List<string>();
        await using (DbDataReader reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) plan.Add(reader.GetString(0));

        var text = string.Join('\n', plan);
        Assert.True(text.Contains("ix_search_cases_last_seen_location"), text);
        Assert.False(text.Contains("Seq Scan on search_cases"), text);
        await tx.RollbackAsync();
    }
}
