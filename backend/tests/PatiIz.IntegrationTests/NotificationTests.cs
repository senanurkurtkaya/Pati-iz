using System.Net;
using System.Net.Http.Json;
using PatiIz.Api.Contracts;
using PatiIz.IntegrationTests.Infrastructure;

namespace PatiIz.IntegrationTests;

/// <summary>Outbox + worker: ilk ihbar hemen, 15 dakika içindekiler tek özet; sahip bildirimi kapatabilir.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class NotificationTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task First_sighting_is_mailed_immediately_and_later_ones_are_batched_into_one_digest()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync(petName: "Duman"));
        var anonymous = await ApiClient.CreateAsync(_factory);

        // Outbox kaydı ihbarla aynı commit'te yazılır.
        var first = await ApiClient.ReadAsync<SubmitSightingResponse>(
            await anonymous.SubmitSightingAsync(c.PublicId, contact: "+90 555 000 00 00", contactConsent: true));
        Assert.Equal(1L, await TestDb.ScalarAsync<long>(containers,
            "SELECT count(*) FROM outbox_messages WHERE type = 'sighting.submitted' AND payload->>'sightingId' = @p0",
            first.Id.ToString()));

        await _factory.ProcessOutboxAsync();
        var immediate = Assert.Single(_factory.Emails.To(owner.Email));
        Assert.Equal("Duman için yeni bir ihbar var", immediate.Subject);
        Assert.Contains($"http://pati-iz.test/panel/vakalar/{c.Id}", immediate.TextBody);
        // E-postada iletişim bilgisi, tam konum ve not yok.
        Assert.DoesNotContain("555", immediate.TextBody + immediate.HtmlBody);
        Assert.DoesNotContain("40.99", immediate.TextBody + immediate.HtmlBody);
        Assert.DoesNotContain("bankın", immediate.TextBody + immediate.HtmlBody);

        // Pencere içinde gelen iki ihbar: hemen e-posta gitmez, tek özet planlanır.
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        await anonymous.SubmitSightingAsync(c.PublicId);
        _factory.Clock.Advance(TimeSpan.FromMinutes(3));
        await anonymous.SubmitSightingAsync(c.PublicId);
        await _factory.ProcessOutboxAsync();
        Assert.Single(_factory.Emails.To(owner.Email));
        Assert.Equal(1L, await TestDb.ScalarAsync<long>(containers,
            "SELECT count(*) FROM outbox_messages WHERE type = 'sighting.digest' AND payload->>'caseId' = @p0 AND processed_at_utc IS NULL",
            c.Id.ToString()));

        // Özet zamanı (ilk gönderimden 15 dk sonra) gelince iki ihbar tek e-postada.
        _factory.Clock.Advance(TimeSpan.FromMinutes(11));
        await _factory.ProcessOutboxAsync();
        var mails = _factory.Emails.To(owner.Email);
        Assert.Equal(2, mails.Count);
        Assert.Equal("Duman için 2 yeni ihbar", mails[1].Subject);

        // Özetten sonra pencere yeniden başlar: hemen gelen ihbar yeni bir özete gider.
        await anonymous.SubmitSightingAsync(c.PublicId);
        await _factory.ProcessOutboxAsync();
        Assert.Equal(2, _factory.Emails.To(owner.Email).Count);
        _factory.Clock.Advance(TimeSpan.FromMinutes(16));
        await _factory.ProcessOutboxAsync();
        Assert.Equal("Duman için 1 yeni ihbar", _factory.Emails.To(owner.Email)[2].Subject);

        // Pencere boşken gelen ihbar yine hemen gider.
        _factory.Clock.Advance(TimeSpan.FromMinutes(16));
        await anonymous.SubmitSightingAsync(c.PublicId);
        await _factory.ProcessOutboxAsync();
        Assert.Equal("Duman için yeni bir ihbar var", _factory.Emails.To(owner.Email)[3].Subject);
    }

    [Fact]
    public async Task Owner_can_turn_notifications_off_and_on()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        Assert.True(c.NotifyOnNewSightings);

        var off = await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/notifications", new SetNotificationsRequest(false), ApiClient.Json);
        Assert.False((await ApiClient.ReadAsync<OwnerCaseResponse>(off)).NotifyOnNewSightings);

        var anonymous = await ApiClient.CreateAsync(_factory);
        await anonymous.SubmitSightingAsync(c.PublicId);
        await _factory.ProcessOutboxAsync();
        Assert.Empty(_factory.Emails.To(owner.Email));

        await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/notifications", new SetNotificationsRequest(true), ApiClient.Json);
        await anonymous.SubmitSightingAsync(c.PublicId);
        await _factory.ProcessOutboxAsync();
        Assert.Single(_factory.Emails.To(owner.Email));

        // Başka hesap bildirimi değiştiremez.
        var stranger = await ApiClient.RegisteredOwnerAsync(_factory);
        var denied = await stranger.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/notifications", new SetNotificationsRequest(false), ApiClient.Json);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    [Fact]
    public async Task Failed_email_is_retried_with_backoff_and_not_lost()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(_factory);
        await _factory.ProcessOutboxAsync(); // önceki testlerden kalan mesajlar hatayı tüketmesin
        var s = await ApiClient.ReadAsync<SubmitSightingResponse>(await anonymous.SubmitSightingAsync(c.PublicId));

        _factory.Emails.FailNext = 1;
        await _factory.ProcessOutboxAsync();
        Assert.Empty(_factory.Emails.To(owner.Email));
        Assert.Equal(1, await TestDb.ScalarAsync<int>(containers,
            "SELECT attempts FROM outbox_messages WHERE payload->>'sightingId' = @p0", s.Id.ToString()));

        // Geri çekilme süresi dolmadan tekrar denenmez; dolunca gönderilir.
        await _factory.ProcessOutboxAsync();
        Assert.Empty(_factory.Emails.To(owner.Email));
        _factory.Clock.Advance(TimeSpan.FromSeconds(11));
        await _factory.ProcessOutboxAsync();
        Assert.Single(_factory.Emails.To(owner.Email));
    }
}
