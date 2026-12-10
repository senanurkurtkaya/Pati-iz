using System.Net;
using System.Net.Http.Json;
using PatiIz.Api.Contracts;
using PatiIz.Domain.Cases;
using PatiIz.IntegrationTests.Infrastructure;
using PatiIz.UnitTests;

namespace PatiIz.IntegrationTests;

/// <summary>Herkese açık kayıp ilanları listesi (kartlar).</summary>
[Collection(IntegrationCollection.Name)]
public sealed class PublicListingTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Lists_open_cases_newest_first_without_location()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var older = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(petName: "Eski", species: "Dog"));
        var newer = await ApiClient.ReadAsync<OwnerCaseResponse>(
            await owner.CreateCaseAsync(TestImages.JpegWithExif(320, 240), petName: "Yeni"));
        var found = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(petName: "Bulundu"));
        Assert.Equal(HttpStatusCode.OK, (await owner.Http.PatchAsJsonAsync($"/api/cases/{found.Id}/status",
            new ChangeCaseStatusRequest(CaseStatus.Found), ApiClient.Json)).StatusCode);

        var anonymous = await ApiClient.CreateAsync(_factory);
        var response = await anonymous.Http.GetAsync("/api/public/cases?pageSize=48");
        var raw = await response.Content.ReadAsStringAsync();
        var page = await ApiClient.ReadAsync<PublicCaseListResponse>(response);

        var ids = page.Items.Select(i => i.PublicId).ToList();
        Assert.True(ids.IndexOf(newer.PublicId) < ids.IndexOf(older.PublicId), "en yeni ilan önce gelmeli");
        Assert.DoesNotContain(found.PublicId, ids);
        var card = page.Items.Single(i => i.PublicId == newer.PublicId);
        Assert.Equal("Yeni", card.PetName);
        Assert.Equal("Kadıköy, Moda", card.AreaName);
        Assert.StartsWith($"/api/public/cases/{newer.PublicId}/photo?v=", card.PhotoUrl);
        Assert.Null(page.Items.Single(i => i.PublicId == older.PublicId).PhotoUrl);

        // Kartta konum, sahip ya da açıklama yok.
        foreach (var field in new[] { "latitude", "longitude", "location", "owner", "description" })
            Assert.DoesNotContain(field, raw, StringComparison.OrdinalIgnoreCase);

        var dogs = await ApiClient.ReadAsync<PublicCaseListResponse>(await anonymous.Http.GetAsync("/api/public/cases?species=Dog&pageSize=48"));
        Assert.All(dogs.Items, i => Assert.Equal(Species.Dog, i.Species));
        Assert.Contains(dogs.Items, i => i.PublicId == older.PublicId);
    }

    [Fact]
    public async Task Cursor_pages_through_every_open_case_exactly_once()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        for (var i = 0; i < 3; i++) await owner.CreateCaseAsync(petName: $"Sayfa{i}");
        var anonymous = await ApiClient.CreateAsync(_factory);

        var seen = new List<PublicCaseCardResponse>();
        string? cursor = null;
        do
        {
            var url = "/api/public/cases?pageSize=2" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            var page = await ApiClient.ReadAsync<PublicCaseListResponse>(await anonymous.Http.GetAsync(url));
            Assert.True(page.Items.Count <= 2);
            seen.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);

        var expected = await TestDb.ScalarAsync<long>(containers, "SELECT count(*) FROM search_cases WHERE status = 'Open' AND listed_publicly");
        Assert.Equal(expected, seen.Count);
        Assert.Equal(seen.Count, seen.Select(s => s.PublicId).Distinct().Count());
        Assert.Equal(seen.OrderByDescending(s => s.CreatedAtUtc).ThenByDescending(s => s.PublicId, StringComparer.Ordinal)
            .Select(s => s.PublicId), seen.Select(s => s.PublicId));
    }

    [Theory]
    [InlineData("cursor=bozuk")]
    [InlineData("cursor=123.%2F..")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=500")]
    public async Task Invalid_paging_parameters_are_rejected(string query)
    {
        var anonymous = await ApiClient.CreateAsync(_factory);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.Http.GetAsync($"/api/public/cases?{query}")).StatusCode);
    }
}
