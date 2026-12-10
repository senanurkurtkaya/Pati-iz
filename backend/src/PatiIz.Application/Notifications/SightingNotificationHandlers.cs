using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Accounts;
using PatiIz.Application.Outbox;

namespace PatiIz.Application.Notifications;

/// <summary>
/// Yeni ihbar: pencere boşsa sahibe hemen e-posta gider; son gönderimden bu yana pencere dolmadıysa
/// tek bir özet planlanır ve sonraki ihbarlar ona eklenir.
/// E-postada iletişim bilgisi, tam konum ve ihbar notu yer almaz; ayrıntı panelde görülür.
/// </summary>
public sealed class SightingSubmittedHandler(
    IAppDbContext db,
    OwnerProfileService profiles,
    IEmailSender email,
    IOptions<NotificationOptions> options,
    SightingEmailComposer composer,
    TimeProvider clock) : OutboxHandler<SightingSubmitted>
{
    protected override async Task HandleAsync(SightingSubmitted payload, CancellationToken ct)
    {
        var searchCase = await db.Cases.AsNoTracking().SingleOrDefaultAsync(c => c.Id == payload.CaseId, ct);
        if (searchCase is null || !searchCase.NotifyOnNewSightings) return; // vaka silindi veya bildirim kapalı

        var sighting = await db.Sightings.AsNoTracking()
            .Where(s => s.Id == payload.SightingId)
            .Select(s => new { s.SeenAtUtc, s.CreatedAtUtc })
            .SingleOrDefaultAsync(ct);
        if (sighting is null) return;

        var now = clock.GetUtcNow().UtcDateTime;
        var window = options.Value.DigestWindow;
        var state = await db.CaseNotificationStates.SingleOrDefaultAsync(s => s.CaseId == payload.CaseId, ct);
        if (state is null)
        {
            state = new CaseNotificationState(payload.CaseId);
            db.CaseNotificationStates.Add(state);
        }

        // Daha önce bildirilmiş bir ihbar (ör. yeniden denenen mesaj) tekrar gönderilmez.
        if (state.NotifiedThroughUtc >= sighting.CreatedAtUtc) return;

        if (state.CanSendImmediately(now, window))
        {
            state.RecordSent(now, sighting.CreatedAtUtc);
            // Önce durum yazılır: UPDATE satırı kilitler ve xmin'i kontrol eder. Çakışma varsa e-posta gitmeden geri alınır.
            await db.SaveChangesAsync(ct);

            var to = await profiles.FindVerifiedEmailAsync(searchCase.OwnerSub, ct);
            if (to is not null)
                await email.SendAsync(composer.Single(to, searchCase.Id, searchCase.PetName, sighting.SeenAtUtc), ct);
            return;
        }

        if (!state.IsDigestScheduled)
        {
            var dueAt = state.ScheduleDigest(now, window);
            db.OutboxMessages.Add(OutboxMessage.Create(new SightingDigestDue(payload.CaseId), now, dueAt));
            await db.SaveChangesAsync(ct);
        }
    }
}

/// <summary>Özet zamanı geldi: son bildirimden sonra gelen tüm ihbarlar tek e-postada.</summary>
public sealed class SightingDigestHandler(
    IAppDbContext db,
    OwnerProfileService profiles,
    IEmailSender email,
    SightingEmailComposer composer,
    TimeProvider clock) : OutboxHandler<SightingDigestDue>
{
    protected override async Task HandleAsync(SightingDigestDue payload, CancellationToken ct)
    {
        var state = await db.CaseNotificationStates.SingleOrDefaultAsync(s => s.CaseId == payload.CaseId, ct);
        if (state is null) return;

        var searchCase = await db.Cases.AsNoTracking().SingleOrDefaultAsync(c => c.Id == payload.CaseId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (searchCase is null || !searchCase.NotifyOnNewSightings)
        {
            state.ClearDigest();
            await db.SaveChangesAsync(ct);
            return;
        }

        var since = state.NotifiedThroughUtc ?? DateTime.MinValue;
        var pending = await db.Sightings.AsNoTracking()
            .Where(s => s.CaseId == payload.CaseId && s.CreatedAtUtc > since)
            .OrderBy(s => s.CreatedAtUtc)
            .Select(s => new { s.SeenAtUtc, s.CreatedAtUtc })
            .ToListAsync(ct);

        if (pending.Count == 0)
        {
            state.ClearDigest();
            await db.SaveChangesAsync(ct);
            return;
        }

        state.RecordSent(now, pending[^1].CreatedAtUtc);
        await db.SaveChangesAsync(ct);

        var to = await profiles.FindVerifiedEmailAsync(searchCase.OwnerSub, ct);
        if (to is not null)
            await email.SendAsync(
                composer.Digest(to, searchCase.Id, searchCase.PetName, pending.Select(p => p.SeenAtUtc).ToList()), ct);
    }
}

/// <summary>Türkçe bildirim e-postaları. Saatler Türkiye saatiyle (UTC+3) yazılır; panel tarayıcı saatini kullanır.</summary>
public sealed class SightingEmailComposer(IOptions<AppLinkOptions> links)
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    public EmailMessage Single(string to, Guid caseId, string petName, DateTime seenAtUtc)
    {
        var url = links.Value.Link($"/panel/vakalar/{caseId}");
        var subject = $"{petName} için yeni bir ihbar var";
        var text = new StringBuilder()
            .AppendLine("Merhaba,")
            .AppendLine()
            .AppendLine($"{petName} için yeni bir ihbar geldi. Görülme zamanı: {Format(seenAtUtc)}.")
            .AppendLine()
            .AppendLine($"Konumu ve ayrıntıları panelde görebilirsiniz: {url}")
            .AppendLine()
            .AppendLine(Footer)
            .ToString();
        return new EmailMessage(to, subject, text, Html(
            $"<p>{Enc(petName)} için yeni bir ihbar geldi. Görülme zamanı: <strong>{Enc(Format(seenAtUtc))}</strong>.</p>",
            url));
    }

    public EmailMessage Digest(string to, Guid caseId, string petName, IReadOnlyList<DateTime> seenAtUtc)
    {
        var url = links.Value.Link($"/panel/vakalar/{caseId}");
        var subject = $"{petName} için {seenAtUtc.Count} yeni ihbar";
        var lines = seenAtUtc.Select(t => "• Görülme: " + Format(t)).ToList();
        var text = new StringBuilder()
            .AppendLine("Merhaba,")
            .AppendLine()
            .AppendLine($"Son bildirimden bu yana {petName} için {seenAtUtc.Count} yeni ihbar geldi:")
            .AppendLine(string.Join(Environment.NewLine, lines))
            .AppendLine()
            .AppendLine($"Konumları ve ayrıntıları panelde görebilirsiniz: {url}")
            .AppendLine()
            .AppendLine(Footer)
            .ToString();
        var items = string.Concat(seenAtUtc.Select(t => $"<li>Görülme: {Enc(Format(t))}</li>"));
        return new EmailMessage(to, subject, text, Html(
            $"<p>Son bildirimden bu yana {Enc(petName)} için <strong>{seenAtUtc.Count}</strong> yeni ihbar geldi:</p><ul>{items}</ul>",
            url));
    }

    private const string Footer =
        "Bu e-postaları vaka sayfasındaki \"İhbar bildirimleri\" anahtarıyla kapatabilirsiniz.\n— Pati İz";

    private static string Format(DateTime utc) =>
        (utc + TurkeyOffset).ToString("d MMMM yyyy HH:mm", Tr) + " (TSİ)";

    private static string Enc(string value) => WebUtility.HtmlEncode(value);

    private static string Html(string body, string url) =>
        $"""
         <div style="font-family:system-ui,sans-serif;font-size:15px;line-height:1.5;color:#1c1917">
           <p>Merhaba,</p>
           {body}
           <p><a href="{Enc(url)}" style="display:inline-block;padding:10px 16px;background:#d97706;color:#fff;border-radius:10px;text-decoration:none">Panelde görüntüle</a></p>
           <p style="color:#78716c;font-size:13px">Bu e-postaları vaka sayfasındaki “İhbar bildirimleri” anahtarıyla kapatabilirsiniz.<br>— Pati İz</p>
         </div>
         """;
}
