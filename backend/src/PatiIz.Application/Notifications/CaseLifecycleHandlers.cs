using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Accounts;
using PatiIz.Application.Cases;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;

namespace PatiIz.Application.Notifications;

/// <summary>"İlanınız hâlâ güncel mi?" Sahip arada onayladıysa ya da ilan kapandıysa gönderilmez.</summary>
public sealed class StaleCaseReminderHandler(
    IAppDbContext db, OwnerProfileService profiles, IEmailSender email, CaseLifecycleEmailComposer composer,
    IOptions<StaleCaseOptions> options) : OutboxHandler<StaleCaseReminderDue>
{
    protected override async Task HandleAsync(StaleCaseReminderDue payload, CancellationToken ct)
    {
        var c = await db.Cases.AsNoTracking()
            .Where(x => x.Id == payload.CaseId)
            .Select(x => new { x.OwnerSub, x.PetName, x.Status, x.ActiveSinceUtc })
            .SingleOrDefaultAsync(ct);
        if (c is null || c.Status != CaseStatus.Open || c.ActiveSinceUtc != payload.ActiveSinceUtc) return;

        var to = await profiles.FindVerifiedEmailAsync(c.OwnerSub, ct);
        if (to is null) return;
        var archiveAt = c.ActiveSinceUtc.AddDays(options.Value.ArchiveAfterDays);
        await email.SendAsync(composer.StaleReminder(to, payload.CaseId, c.PetName, archiveAt), ct);
    }
}

public sealed class CaseArchivedHandler(
    IAppDbContext db, OwnerProfileService profiles, IEmailSender email, CaseLifecycleEmailComposer composer)
    : OutboxHandler<CaseArchivedNotice>
{
    protected override async Task HandleAsync(CaseArchivedNotice payload, CancellationToken ct)
    {
        var c = await db.Cases.AsNoTracking()
            .Where(x => x.Id == payload.CaseId)
            .Select(x => new { x.OwnerSub, x.PetName, x.Status })
            .SingleOrDefaultAsync(ct);
        if (c is null || c.Status != CaseStatus.Archived) return;

        var to = await profiles.FindVerifiedEmailAsync(c.OwnerSub, ct);
        if (to is not null) await email.SendAsync(composer.Archived(to, payload.CaseId, c.PetName), ct);
    }
}

public sealed class CaseRemovedHandler(
    IAppDbContext db, OwnerProfileService profiles, IEmailSender email, CaseLifecycleEmailComposer composer)
    : OutboxHandler<CaseRemovedNotice>
{
    protected override async Task HandleAsync(CaseRemovedNotice payload, CancellationToken ct)
    {
        var c = await db.Cases.AsNoTracking()
            .Where(x => x.Id == payload.CaseId)
            .Select(x => new { x.OwnerSub, x.PetName, x.Status, x.RemovalReason })
            .SingleOrDefaultAsync(ct);
        if (c is null || c.Status != CaseStatus.Removed) return; // arada geri alındıysa e-posta gitmez

        var to = await profiles.FindVerifiedEmailAsync(c.OwnerSub, ct);
        if (to is not null) await email.SendAsync(composer.Removed(to, payload.CaseId, c.PetName, c.RemovalReason ?? ""), ct);
    }
}

/// <summary>İlan yaşam döngüsü e-postaları (hatırlatma, arşiv, moderasyon). Saatler TSİ.</summary>
public sealed class CaseLifecycleEmailComposer(IOptions<AppLinkOptions> links)
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    public EmailMessage StaleReminder(string to, Guid caseId, string petName, DateTime archiveAtUtc)
    {
        var url = links.Value.Link($"/panel/vakalar/{caseId}");
        var date = (archiveAtUtc + TurkeyOffset).ToString("d MMMM yyyy", Tr);
        return Compose(to, $"{petName} ilanınız hâlâ güncel mi?",
            $"{petName} için verdiğiniz ilan uzun süredir güncellenmedi. Hâlâ arıyorsanız panelde " +
            $"\"Hâlâ arıyorum\" düğmesine basın. Basmazsanız ilan {date} tarihinde arşive alınır ve listeden düşer; " +
            "arşivdeki ilanı istediğiniz zaman yeniden açabilirsiniz. Hayvanınızı bulduysanız ilanı \"Bulundu\" olarak işaretleyin.",
            url, "Panelde aç");
    }

    public EmailMessage Archived(string to, Guid caseId, string petName) =>
        Compose(to, $"{petName} ilanınız arşive alındı",
            $"{petName} için verdiğiniz ilan uzun süre onaylanmadığı için arşive alındı. Kayıp ilanları listesinde ve " +
            "aramada artık görünmüyor; ilan ve ihbarlar silinmedi. Hâlâ arıyorsanız panelden tek tıkla yeniden açabilirsiniz.",
            links.Value.Link($"/panel/vakalar/{caseId}"), "İlanı yeniden aç");

    public EmailMessage Removed(string to, Guid caseId, string petName, string reason) =>
        Compose(to, $"{petName} ilanınız yayından kaldırıldı",
            $"{petName} için verdiğiniz ilan moderatörlerimiz tarafından yayından kaldırıldı. Gerekçe: {reason}\n" +
            "Bunun bir hata olduğunu düşünüyorsanız bu e-postayı yanıtlayarak bize ulaşabilirsiniz.",
            links.Value.Link($"/panel/vakalar/{caseId}"), "Panelde görüntüle");

    private static EmailMessage Compose(string to, string subject, string body, string url, string action)
    {
        var text = new StringBuilder()
            .AppendLine("Merhaba,").AppendLine().AppendLine(body).AppendLine()
            .AppendLine($"{action}: {url}").AppendLine().AppendLine("— Pati İz").ToString();
        var html = $"""
            <div style="font-family:system-ui,sans-serif;font-size:15px;line-height:1.5;color:#1c1917">
              <p>Merhaba,</p>
              <p>{WebUtility.HtmlEncode(body).Replace("\n", "<br>")}</p>
              <p><a href="{WebUtility.HtmlEncode(url)}" style="display:inline-block;padding:10px 16px;background:#b45309;color:#fff;border-radius:10px;text-decoration:none">{WebUtility.HtmlEncode(action)}</a></p>
              <p style="color:#57534e;font-size:13px">— Pati İz</p>
            </div>
            """;
        return new EmailMessage(to, subject, text, html);
    }
}
