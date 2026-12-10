using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;

namespace PatiIz.Application.Cases;

public sealed record StaleCaseResult(int RemindersScheduled, int Archived);

/// <summary>
/// Uzun süre onaylanmayan açık ilanlar. <see cref="StaleCaseOptions.ReminderAfterDays"/> gün sonra sahibe hatırlatma
/// (onay dönemi başına bir kez), <see cref="StaleCaseOptions.ArchiveAfterDays"/> gün sonra arşiv. Durum değişikliği ile
/// e-posta mesajı aynı commit'te outbox'a yazılır. Worker'da zamanlanmış çalışır; tekrar çalıştırmak güvenlidir.
/// </summary>
public sealed partial class StaleCaseService(
    IAppDbContext db,
    IOptions<StaleCaseOptions> options,
    TimeProvider clock,
    ILogger<StaleCaseService> logger)
{
    public async Task<StaleCaseResult> RunAsync(CancellationToken ct)
    {
        var o = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var archiveCutoff = now.AddDays(-o.ArchiveAfterDays);
        var reminderCutoff = now.AddDays(-o.ReminderAfterDays);

        var archived = 0;
        while (true)
        {
            var batch = await db.Cases
                .Where(c => c.Status == CaseStatus.Open && c.ActiveSinceUtc <= archiveCutoff)
                .OrderBy(c => c.ActiveSinceUtc)
                .Take(o.BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0) break;
            foreach (var c in batch)
            {
                c.Archive(now);
                db.OutboxMessages.Add(OutboxMessage.Create(new CaseArchivedNotice(c.Id), now));
            }
            await db.SaveChangesAsync(ct);
            archived += batch.Count;
        }

        var reminders = 0;
        while (true)
        {
            var batch = await db.Cases
                .Where(c => c.Status == CaseStatus.Open && c.StaleReminderSentAtUtc == null
                            && c.ActiveSinceUtc <= reminderCutoff)
                .OrderBy(c => c.ActiveSinceUtc)
                .Take(o.BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0) break;
            foreach (var c in batch)
            {
                c.MarkStaleReminderSent(now);
                db.OutboxMessages.Add(OutboxMessage.Create(new StaleCaseReminderDue(c.Id, c.ActiveSinceUtc), now));
            }
            await db.SaveChangesAsync(ct);
            reminders += batch.Count;
        }

        if (archived + reminders > 0) LogRun(reminders, archived);
        return new StaleCaseResult(reminders, archived);
    }

    [LoggerMessage(EventId = 4210, Level = LogLevel.Information,
        Message = "Stale cases: {Reminders} reminders scheduled, {Archived} cases archived")]
    private partial void LogRun(int reminders, int archived);
}
