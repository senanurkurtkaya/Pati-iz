using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PatiIz.Api.Contracts;
using PatiIz.Domain.Cases;
using PatiIz.IntegrationTests.Infrastructure;
using PatiIz.UnitTests;
using SkiaSharp;

namespace PatiIz.IntegrationTests;

/// <summary>Vaka düzenleme (xmin ile iyimser eşzamanlılık) ve ilan fotoğrafı değiştirme.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class CaseEditTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static UpdateCaseRequest Edit(OwnerCaseResponse c, string petName = "Pamuk Hanım", uint? version = null) => new(
        petName, "Gri tasmalı, çok ürkek", DateTimeOffset.UtcNow.AddHours(-3), 41.0151, 28.9795, "Fatih, Sultanahmet",
        version ?? c.Version);

    [Fact]
    public async Task Owner_updates_text_and_location_with_version_check()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());

        var updated = await ApiClient.ReadAsync<OwnerCaseResponse>(
            await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}", Edit(c), ApiClient.Json));
        Assert.Equal("Pamuk Hanım", updated.PetName);
        Assert.Equal("Fatih, Sultanahmet", updated.AreaName);
        Assert.Equal(41.0151, updated.LastSeenLocation.Latitude);
        Assert.Equal(28.9795, updated.LastSeenLocation.Longitude);
        Assert.NotEqual(c.Version, updated.Version);

        // Eski sürümle (başka sekmede açık kalmış form) güncelleme: 409, değişiklik yazılmaz.
        var stale = await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}", Edit(c, "Eski Ad"), ApiClient.Json);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("concurrency_conflict", await Problem.CodeAsync(stale));
        var current = await owner.Http.GetFromJsonAsync<OwnerCaseResponse>($"/api/cases/{c.Id}", ApiClient.Json);
        Assert.Equal("Pamuk Hanım", current!.PetName);

        // Public sayfa yeni semti ve yaklaşık konumu gösterir.
        var anonymous = await ApiClient.CreateAsync(_factory);
        var pub = await anonymous.Http.GetFromJsonAsync<PublicCaseResponse>($"/api/public/cases/{c.PublicId}", ApiClient.Json);
        Assert.Equal("Fatih, Sultanahmet", pub!.AreaName);
        Assert.Equal(41.02, pub.ApproximateLocation.Latitude);

        // Başka hesap düzenleyemez; kapalı vaka düzenlenemez.
        var stranger = await ApiClient.RegisteredOwnerAsync(_factory);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.Http.PatchAsJsonAsync($"/api/cases/{c.Id}", Edit(current), ApiClient.Json)).StatusCode);

        await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/status", new ChangeCaseStatusRequest(CaseStatus.Found), ApiClient.Json);
        var closed = await owner.Http.GetFromJsonAsync<OwnerCaseResponse>($"/api/cases/{c.Id}", ApiClient.Json);
        var afterClose = await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}", Edit(closed!), ApiClient.Json);
        Assert.Equal(HttpStatusCode.Conflict, afterClose.StatusCode);
        Assert.Equal("case_not_open", await Problem.CodeAsync(afterClose));
    }

    [Fact]
    public async Task Replacing_photo_writes_new_object_commits_then_deletes_old_object()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(TestImages.JpegWithExif(640, 480)));
        var oldKey = await TestDb.ScalarAsync<string>(containers, "SELECT storage_key FROM media_assets WHERE case_id = @p0", c.Id);
        Assert.NotNull(oldKey);
        Assert.True(await TestDb.ObjectExistsAsync(containers, oldKey));

        var replaced = await ApiClient.ReadAsync<OwnerCaseResponse>(await ReplacePhotoAsync(owner, c.Id,
            TestImages.Encode(300, 200, SKEncodedImageFormat.Png), "image/png"));
        Assert.NotEqual(c.PhotoUrl, replaced.PhotoUrl); // sürüm parametresi önbelleği atlatır

        var newKey = await TestDb.ScalarAsync<string>(containers, "SELECT storage_key FROM media_assets WHERE case_id = @p0", c.Id);
        Assert.NotEqual(oldKey, newKey);
        Assert.True(await TestDb.ObjectExistsAsync(containers, newKey!));
        Assert.Equal(1L, await TestDb.ScalarAsync<long>(containers, "SELECT count(*) FROM media_assets WHERE case_id = @p0", c.Id));

        // Eski nesne commit'ten sonra worker tarafından silinir.
        Assert.True(await TestDb.ObjectExistsAsync(containers, oldKey));
        await _factory.ProcessOutboxAsync();
        Assert.False(await TestDb.ObjectExistsAsync(containers, oldKey));

        var anonymous = await ApiClient.CreateAsync(_factory);
        var photo = await anonymous.Http.GetAsync(replaced.PhotoUrl);
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        using var bitmap = SKBitmap.Decode(await photo.Content.ReadAsByteArrayAsync());
        Assert.Equal(300, bitmap.Width);

        // Geçersiz dosya: 400, mevcut fotoğraf yerinde kalır.
        var invalid = await ReplacePhotoAsync(owner, c.Id, "metin"u8.ToArray(), "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(newKey, await TestDb.ScalarAsync<string>(containers, "SELECT storage_key FROM media_assets WHERE case_id = @p0", c.Id));

        // Fotoğrafsız vakaya da fotoğraf eklenebilir.
        var noPhoto = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        Assert.Null(noPhoto.PhotoUrl);
        var added = await ApiClient.ReadAsync<OwnerCaseResponse>(await ReplacePhotoAsync(owner, noPhoto.Id,
            TestImages.Encode(200, 200, SKEncodedImageFormat.Webp), "image/webp"));
        Assert.NotNull(added.PhotoUrl);
    }

    private static Task<HttpResponseMessage> ReplacePhotoAsync(ApiClient client, Guid caseId, byte[] bytes, string type)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        var form = new MultipartFormDataContent { { content, "photo", "yeni.jpg" } };
        return client.Http.PutAsync($"/api/cases/{caseId}/photo", form);
    }
}
