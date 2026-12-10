using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Outbox;

namespace PatiIz.Application.Accounts;

/// <summary>
/// KVKK "hesabımı sil".
/// 1. Tek transaction: vakalar, ihbarlar, bildirim durumu, medya satırları, profil ve tüm oturumlar silinir;
///    depo nesneleri ve kimlik sağlayıcıdaki hesap için outbox mesajları yazılır.
/// 2. Commit'ten sonra hesap kimlik sağlayıcıdan hemen silinmeye çalışılır. Başarısızsa mesaj outbox'ta kalır ve
///    worker üstel geri çekilmeyle yeniden dener. Uygulama verisi her durumda silinmiş olur.
/// </summary>
public sealed partial class AccountDeletionService(
    IAppDbContext db,
    IIdentityProviderAccountDeleter identityProvider,
    TimeProvider clock,
    ILogger<AccountDeletionService> logger)
{
    public async Task<AccountDeletionResult> DeleteAsync(string subject, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var identityMessage = OutboxMessage.Create(new IdentityAccountDeletion(subject), now);

        int cases;
        int objects;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var caseIds = db.Cases.Where(c => c.OwnerSub == subject).Select(c => c.Id);
            var sightingIds = db.Sightings.Where(s => caseIds.Contains(s.CaseId)).Select(s => s.Id);
            var media = db.MediaAssets.Where(m =>
                (m.CaseId != null && caseIds.Contains(m.CaseId.Value)) ||
                (m.SightingId != null && sightingIds.Contains(m.SightingId.Value)));

            var keys = await media.Select(m => m.StorageKey).ToListAsync(ct);
            foreach (var key in keys)
                db.OutboxMessages.Add(OutboxMessage.Create(new MediaObjectDeletion(key), now));
            db.OutboxMessages.Add(identityMessage);
            await db.SaveChangesAsync(ct);

            // FK'ler Restrict: çocuktan ebeveyne doğru.
            await media.ExecuteDeleteAsync(ct);
            await db.CaseNotificationStates.Where(s => caseIds.Contains(s.CaseId)).ExecuteDeleteAsync(ct);
            await db.Sightings.Where(s => caseIds.Contains(s.CaseId)).ExecuteDeleteAsync(ct);
            cases = await db.Cases.Where(c => c.OwnerSub == subject).ExecuteDeleteAsync(ct);
            await db.OwnerProfiles.Where(p => p.Subject == subject).ExecuteDeleteAsync(ct);
            await db.AuthSessions.Where(s => s.Subject == subject).ExecuteDeleteAsync(ct);

            await tx.CommitAsync(ct);
            objects = keys.Count;
        }
        LogDeleted(subject, cases, objects);

        try
        {
            await identityProvider.DeleteAccountAsync(subject, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogIdentityDeletionDeferred(ex, subject);
            return new AccountDeletionResult(IdentityAccountDeleted: false);
        }

        // Worker aynı mesajı bu arada işlemiş olabilir; yalnız hâlâ bekliyorsa kapatılır.
        await db.OutboxMessages
            .Where(m => m.Id == identityMessage.Id && m.ProcessedAtUtc == null)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.ProcessedAtUtc, now), CancellationToken.None);
        return new AccountDeletionResult(IdentityAccountDeleted: true);
    }

    [LoggerMessage(EventId = 4300, Level = LogLevel.Information,
        Message = "Account {Subject} data deleted with {Cases} cases; {Objects} media objects scheduled for deletion")]
    private partial void LogDeleted(string subject, int cases, int objects);

    [LoggerMessage(EventId = 4301, Level = LogLevel.Warning,
        Message = "Identity provider account {Subject} could not be deleted now; the outbox will retry")]
    private partial void LogIdentityDeletionDeferred(Exception ex, string subject);
}

/// <param name="IdentityAccountDeleted">false: kimlik sağlayıcıdaki silme outbox'a bırakıldı.</param>
public sealed record AccountDeletionResult(bool IdentityAccountDeleted);

/// <summary>Kimlik sağlayıcıdaki hesabı siler (outbox üzerinden yeniden denenen yol).</summary>
public sealed class IdentityAccountDeletionHandler(IIdentityProviderAccountDeleter identityProvider)
    : OutboxHandler<IdentityAccountDeletion>
{
    protected override Task HandleAsync(IdentityAccountDeletion payload, CancellationToken ct) =>
        identityProvider.DeleteAccountAsync(payload.Subject, ct);
}
