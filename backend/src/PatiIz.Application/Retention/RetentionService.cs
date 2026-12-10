using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;

namespace PatiIz.Application.Retention;

public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    /// <summary>Vaka kapandıktan bu kadar gün sonra ihbarcının ve ilan sahibinin iletişim bilgisi silinir.</summary>
    public int ContactDays { get; set; } = 30;

    /// <summary>Vaka kapandıktan bu kadar gün sonra ihbar fotoğrafları ve tam konumları silinir.</summary>
    public int SightingDataDays { get; set; } = 90;

    /// <summary>İşlenmiş outbox kayıtları bu kadar gün sonra temizlenir.</summary>
    public int ProcessedOutboxDays { get; set; } = 14;

    public int BatchSize { get; set; } = 200;
}

public sealed record RetentionResult(int ContactsErased, int LocationsErased, int PhotosDeleted, int OutboxPurged);

/// <summary>
/// Veri yaşam döngüsü. Worker'da zamanlanmış olarak çalışır; tekrar çalıştırmak güvenlidir.
/// Fotoğraf satırı silinir ve nesnenin silinmesi aynı transaction'da outbox'a yazılır.
/// </summary>
public sealed partial class RetentionService(
    IAppDbContext db,
    IOptions<RetentionOptions> options,
    TimeProvider clock,
    ILogger<RetentionService> logger)
{
    public async Task<RetentionResult> RunAsync(CancellationToken ct)
    {
        var o = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var contactCutoff = now.AddDays(-o.ContactDays);
        var dataCutoff = now.AddDays(-o.SightingDataDays);

        var contacts = 0;
        while (true)
        {
            var batch = await db.Sightings
                .Where(s => s.ReporterContact != null || s.ContactConsentAtUtc != null)
                .Where(s => db.Cases.Any(c => c.Id == s.CaseId && c.Status != CaseStatus.Open && c.ClosedAtUtc <= contactCutoff))
                .OrderBy(s => s.Id)
                .Take(o.BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0) break;
            foreach (var s in batch) s.EraseContact();
            await db.SaveChangesAsync(ct);
            contacts += batch.Count;
        }

        // İlan sahibinin herkese açık iletişim bilgisi: ilan kapandıktan/arşivlendikten/kaldırıldıktan ContactDays gün sonra.
        while (true)
        {
            var batch = await db.Cases
                .Where(c => c.ContactPhone != null || c.ContactEmail != null || c.ContactConsentAtUtc != null)
                .Where(c => c.Status != CaseStatus.Open && c.ClosedAtUtc <= contactCutoff)
                .OrderBy(c => c.Id)
                .Take(o.BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0) break;
            foreach (var c in batch) c.EraseContact();
            await db.SaveChangesAsync(ct);
            contacts += batch.Count;
        }

        var locations = 0;
        var photos = 0;
        while (true)
        {
            var batch = await db.Sightings
                .Where(s => s.LocationErasedAtUtc == null)
                .Where(s => db.Cases.Any(c => c.Id == s.CaseId && c.Status != CaseStatus.Open && c.ClosedAtUtc <= dataCutoff))
                .OrderBy(s => s.Id)
                .Take(o.BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0) break;

            var ids = batch.Select(s => s.Id).ToList();
            var media = await db.MediaAssets.Where(m => m.SightingId != null && ids.Contains(m.SightingId.Value)).ToListAsync(ct);
            foreach (var m in media)
            {
                db.MediaAssets.Remove(m);
                db.OutboxMessages.Add(OutboxMessage.Create(new MediaObjectDeletion(m.StorageKey), now));
            }
            foreach (var s in batch) s.EraseLocation(now);

            // Satır silme ile nesne silme mesajı aynı commit'te: ya ikisi ya hiçbiri.
            await db.SaveChangesAsync(ct);
            locations += batch.Count;
            photos += media.Count;
        }

        var purged = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc != null && m.ProcessedAtUtc < now.AddDays(-o.ProcessedOutboxDays))
            .ExecuteDeleteAsync(ct);

        // Süresi dolmuş BFF oturumları (çerez zaten geçersiz; şifreli bilet satırı da kalmasın).
        purged += await db.AuthSessions.Where(s => s.ExpiresAtUtc != null && s.ExpiresAtUtc < now).ExecuteDeleteAsync(ct);

        var result = new RetentionResult(contacts, locations, photos, purged);
        if (contacts + locations + photos + purged > 0)
            LogRetention(contacts, locations, photos, purged);
        return result;
    }

    [LoggerMessage(EventId = 4200, Level = LogLevel.Information,
        Message = "Retention: {Contacts} contacts erased, {Locations} sighting locations erased, {Photos} photos scheduled for deletion, {Outbox} outbox rows and expired sessions purged")]
    private partial void LogRetention(int contacts, int locations, int photos, int outbox);
}
