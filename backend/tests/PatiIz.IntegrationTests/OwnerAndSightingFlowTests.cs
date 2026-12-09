using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PatiIz.Api.Contracts;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Sightings;
using PatiIz.IntegrationTests.Infrastructure;
using PatiIz.UnitTests;
using SkiaSharp;

namespace PatiIz.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class OwnerAndSightingFlowTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Full_flow_register_case_anonymous_sighting_review_and_close()
    {
        // 1) Sahip kayıt olur, fotoğraflı vaka açar.
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var me = await owner.Http.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me", ApiClient.Json);
        Assert.NotNull(me);

        var created = await owner.CreateCaseAsync(TestImages.JpegWithExif(640, 480));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ownerCase = await ApiClient.ReadAsync<OwnerCaseResponse>(created);
        Assert.Equal("Kadıköy, Moda", ownerCase.AreaName);
        Assert.Equal(40.98765, ownerCase.LastSeenLocation.Latitude);
        Assert.Equal(29.02543, ownerCase.LastSeenLocation.Longitude);
        Assert.NotNull(ownerCase.PhotoUrl);

        // 2) Bağlantıyı açan anonim kişi public vakayı görür: tam konum ve sahip bilgisi yok.
        var anonymous = await ApiClient.CreateAsync(_factory);
        var publicJson = await anonymous.Http.GetStringAsync($"/api/public/cases/{ownerCase.PublicId}");
        using (var doc = JsonDocument.Parse(publicJson))
        {
            var root = doc.RootElement;
            Assert.False(root.TryGetProperty("ownerId", out _));
            Assert.False(root.TryGetProperty("id", out _));
            Assert.False(root.TryGetProperty("lastSeenLocation", out _));
            Assert.False(root.TryGetProperty("sightingCount", out _));
            Assert.DoesNotContain("@example.com", publicJson);
            Assert.DoesNotContain("40.98765", publicJson);
            Assert.Equal(40.99, root.GetProperty("approximateLocation").GetProperty("latitude").GetDouble());
            Assert.Equal(29.03, root.GetProperty("approximateLocation").GetProperty("longitude").GetDouble());
            Assert.True(root.GetProperty("acceptsSightings").GetBoolean());
        }

        // 3) İlan fotoğrafı herkese açık; WebP ve EXIF/GPS temizlenmiş.
        var publicPhoto = await anonymous.Http.GetAsync(ownerCase.PhotoUrl);
        Assert.Equal(HttpStatusCode.OK, publicPhoto.StatusCode);
        Assert.Equal("image/webp", publicPhoto.Content.Headers.ContentType?.MediaType);
        var photoBytes = await publicPhoto.Content.ReadAsByteArrayAsync();
        Assert.False(TestImages.Contains(photoBytes, TestImages.SecretMarker));

        // 4) Anonim fotoğraflı ihbar (hesap yok).
        var sightingResponse = await anonymous.SubmitSightingAsync(
            ownerCase.PublicId, TestImages.Encode(320, 240, SKEncodedImageFormat.Png), "image/png");
        Assert.Equal(HttpStatusCode.Created, sightingResponse.StatusCode);
        var submitted = await ApiClient.ReadAsync<SubmitSightingResponse>(sightingResponse);

        var sightingPhotoUrl = $"/api/cases/{ownerCase.Id}/sightings/{submitted.Id}/photo";

        // 5) Anonim kullanıcı ihbar fotoğrafına ve özel vaka verisine erişemez; HTML'e yönlendirme yok.
        var anonPhoto = await anonymous.Http.GetAsync(sightingPhotoUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, anonPhoto.StatusCode);
        Assert.Null(anonPhoto.Headers.Location);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.Http.GetAsync($"/api/cases/{ownerCase.Id}/sightings")).StatusCode);

        // 6) Başka hesap: vaka, ihbarlar, ihbar fotoğrafı ve durum değişikliği → 404 (varlık sızdırılmaz).
        var stranger = await ApiClient.RegisteredOwnerAsync(_factory);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.GetAsync($"/api/cases/{ownerCase.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.GetAsync($"/api/cases/{ownerCase.Id}/sightings")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.GetAsync(sightingPhotoUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.PatchAsJsonAsync(
            $"/api/cases/{ownerCase.Id}/status", new ChangeCaseStatusRequest(CaseStatus.Closed), ApiClient.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.PatchAsJsonAsync(
            $"/api/cases/{ownerCase.Id}/sightings/{submitted.Id}/status",
            new ChangeSightingStatusRequest(SightingStatus.Dismissed), ApiClient.Json)).StatusCode);
        Assert.Empty((await stranger.Http.GetFromJsonAsync<OwnerCaseResponse[]>("/api/cases/mine", ApiClient.Json))!);

        // 7) Sahip ihbarı tam konumuyla görür, fotoğrafını açar ve inceler.
        var sightings = await owner.Http.GetFromJsonAsync<SightingResponse[]>(
            $"/api/cases/{ownerCase.Id}/sightings", ApiClient.Json);
        var sighting = Assert.Single(sightings!);
        Assert.Equal(40.9901, sighting.Location.Latitude);
        Assert.Equal(29.0281, sighting.Location.Longitude);
        Assert.Equal(SightingStatus.Pending, sighting.Status);
        Assert.Equal("Moda sahilinde, bir bankın altında gördüm", sighting.Note);

        var ownerPhoto = await owner.Http.GetAsync(sightingPhotoUrl);
        Assert.Equal(HttpStatusCode.OK, ownerPhoto.StatusCode);
        Assert.Equal("image/webp", ownerPhoto.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", ownerPhoto.Headers.CacheControl?.ToString());

        var reviewed = await owner.Http.PatchAsJsonAsync($"/api/cases/{ownerCase.Id}/sightings/{submitted.Id}/status",
            new ChangeSightingStatusRequest(SightingStatus.Relevant), ApiClient.Json);
        Assert.Equal(SightingStatus.Relevant, (await ApiClient.ReadAsync<SightingResponse>(reviewed)).Status);

        // 8) Hayvan bulundu: vaka kapanır, public sayfa durumu gösterir, yeni ihbar 409 alır.
        var closed = await owner.Http.PatchAsJsonAsync($"/api/cases/{ownerCase.Id}/status",
            new ChangeCaseStatusRequest(CaseStatus.Found), ApiClient.Json);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal(CaseStatus.Found, (await ApiClient.ReadAsync<OwnerCaseResponse>(closed)).Status);

        var publicAfter = await anonymous.Http.GetFromJsonAsync<PublicCaseResponse>(
            $"/api/public/cases/{ownerCase.PublicId}", ApiClient.Json);
        Assert.Equal(CaseStatus.Found, publicAfter!.Status);
        Assert.False(publicAfter.AcceptsSightings);
        Assert.NotNull(publicAfter.ClosedAtUtc);

        var rejected = await anonymous.SubmitSightingAsync(ownerCase.PublicId);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Equal("case_not_open", await Problem.CodeAsync(rejected));

        // Kapalı vaka yeniden kapatılamaz.
        var again = await owner.Http.PatchAsJsonAsync($"/api/cases/{ownerCase.Id}/status",
            new ChangeCaseStatusRequest(CaseStatus.Closed), ApiClient.Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Public_photo_endpoint_only_serves_case_photo()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var noPhotoCase = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        Assert.Null(noPhotoCase.PhotoUrl);

        // Fotoğraflı ihbar olsa bile ilan fotoğrafı yoksa public uç 404 döner.
        var anonymous = await ApiClient.CreateAsync(_factory);
        var s = await anonymous.SubmitSightingAsync(noPhotoCase.PublicId, TestImages.Encode(50, 50, SKEncodedImageFormat.Jpeg));
        Assert.Equal(HttpStatusCode.Created, s.StatusCode);

        var publicPhoto = await anonymous.Http.GetAsync($"/api/public/cases/{noPhotoCase.PublicId}/photo");
        Assert.Equal(HttpStatusCode.NotFound, publicPhoto.StatusCode);

        // Geçersiz veya uydurma publicId'ler de 404.
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.Http.GetAsync("/api/public/cases/..%2f..%2fetc/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.Http.GetAsync("/api/public/cases/abcdefghijkmnp/photo")).StatusCode);
    }

    [Fact]
    public async Task Invalid_photos_are_rejected_and_nothing_is_saved()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);

        var textAsJpeg = await owner.CreateCaseAsync("bu bir fotoğraf değil"u8.ToArray(), "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, textAsJpeg.StatusCode);
        Assert.Equal("invalid_image", await Problem.CodeAsync(textAsJpeg));

        var pngDeclaredAsJpeg = await owner.CreateCaseAsync(TestImages.Encode(20, 20, SKEncodedImageFormat.Png), "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, pngDeclaredAsJpeg.StatusCode);

        var gif = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.CreateCaseAsync(gif, "image/gif")).StatusCode);

        // 5 MB'ı aşan dosya (istek sınırı 6 MB'ın altında) → 400.
        var big = new byte[5 * 1024 * 1024 + 10];
        TestImages.Encode(10, 10, SKEncodedImageFormat.Jpeg).CopyTo(big, 0);
        var tooBig = await owner.CreateCaseAsync(big);
        Assert.Equal(HttpStatusCode.BadRequest, tooBig.StatusCode);
        Assert.Equal("invalid_image", await Problem.CodeAsync(tooBig));

        // İstek boyutu sınırını aşan gövde → 413.
        var huge = await owner.CreateCaseAsync(new byte[7 * 1024 * 1024]);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, huge.StatusCode);

        Assert.Empty((await owner.Http.GetFromJsonAsync<OwnerCaseResponse[]>("/api/cases/mine", ApiClient.Json))!);

        // Anonim ihbarda da aynı doğrulama.
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(_factory);
        var badSighting = await anonymous.SubmitSightingAsync(c.PublicId, "<?php echo 1; ?>"u8.ToArray(), "image/png");
        Assert.Equal(HttpStatusCode.BadRequest, badSighting.StatusCode);
        var after = await owner.Http.GetFromJsonAsync<OwnerCaseResponse>($"/api/cases/{c.Id}", ApiClient.Json);
        Assert.Equal(0, after!.SightingCount);
    }

    [Fact]
    public async Task Writes_without_csrf_token_are_rejected_and_auth_errors_never_redirect()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());

        var anonymous = await ApiClient.CreateAsync(_factory);
        anonymous.Http.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        var noToken = await anonymous.SubmitSightingAsync(c.PublicId);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Equal("csrf_failed", await Problem.CodeAsync(noToken));

        owner.Http.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        owner.Http.DefaultRequestHeaders.Add("X-XSRF-TOKEN", "forged");
        var forged = await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/status",
            new ChangeCaseStatusRequest(CaseStatus.Closed), ApiClient.Json);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);

        var unauthenticated = await anonymous.Http.GetAsync("/api/cases/mine");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Null(unauthenticated.Headers.Location);
        Assert.Equal("application/problem+json", unauthenticated.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Login_logout_and_wrong_password()
    {
        var client = await ApiClient.CreateAsync(_factory);
        var email = $"giris-{Guid.NewGuid():N}@example.com";
        (await client.Http.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "gizliSifre1"))).EnsureSuccessStatusCode();
        await client.RefreshCsrfAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.Http.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.Http.GetAsync("/api/auth/me")).StatusCode);

        await client.RefreshCsrfAsync();
        var wrong = await client.Http.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "yanlisSifre9"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var ok = await client.Http.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "gizliSifre1"));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/api/auth/me")).StatusCode);

        var other = await ApiClient.CreateAsync(_factory);
        var duplicate = await other.Http.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "gizliSifre1"));
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
    }

    [Fact]
    public async Task Concurrent_close_and_sightings_leave_consistent_data()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(_factory);

        var submits = Enumerable.Range(0, 25).Select(_ => anonymous.SubmitSightingAsync(c.PublicId)).ToList();
        var close = owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/status",
            new ChangeCaseStatusRequest(CaseStatus.Closed), ApiClient.Json);
        var responses = await Task.WhenAll(submits);

        Assert.Equal(HttpStatusCode.OK, (await close).StatusCode);
        var statuses = responses.Select(r => r.StatusCode).ToList();
        Assert.All(statuses, s => Assert.True(s is HttpStatusCode.Created or HttpStatusCode.Conflict, s.ToString()));

        var sightings = await owner.Http.GetFromJsonAsync<SightingResponse[]>($"/api/cases/{c.Id}/sightings", ApiClient.Json);
        Assert.Equal(statuses.Count(s => s == HttpStatusCode.Created), sightings!.Length);

        Assert.Equal(HttpStatusCode.Conflict, (await anonymous.SubmitSightingAsync(c.PublicId)).StatusCode);
    }
}
