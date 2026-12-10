using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PatiIz.Application.Outbox;
using PatiIz.Infrastructure.Persistence;

namespace PatiIz.Infrastructure.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public int PollIntervalSeconds { get; set; } = 5;
    public int MaxAttempts { get; set; } = 10;
}

/// <summary>
/// Outbox mesajlarını tek tek, her biri kendi transaction'ında işler:
/// <c>SELECT … FOR UPDATE SKIP LOCKED</c> ile bir mesaj kilitlenir, işleyici aynı transaction'da çalışır,
/// mesaj işlendi olarak işaretlenip commit edilir. Birden fazla worker aynı mesajı almaz.
/// İşleyici hata verirse her şey geri alınır, deneme sayısı artar ve mesaj geri çekilmeyle yeniden denenir.
/// Teslim garantisi "en az bir kez"dir: e-posta gönderildikten sonra commit başarısız olursa e-posta tekrar gidebilir.
/// </summary>
public sealed partial class OutboxProcessor(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessor> logger)
{
    /// <summary>Zamanı gelmiş mesajları sırayla işler; işlenen (başarılı veya başarısız) mesaj sayısını döner.</summary>
    public async Task<int> ProcessPendingAsync(int maxMessages, CancellationToken ct)
    {
        var count = 0;
        while (count < maxMessages && await ProcessNextAsync(ct)) count++;
        return count;
    }

    /// <summary>Bir mesaj işler. Kuyrukta zamanı gelmiş mesaj yoksa false döner.</summary>
    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        Guid messageId;
        string messageType;
        Exception failure;

        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var now = clock.GetUtcNow().UtcDateTime;
            var message = (await db.OutboxMessages
                .FromSql($"""
                          SELECT * FROM outbox_messages
                          WHERE processed_at_utc IS NULL AND failed_at_utc IS NULL AND available_at_utc <= {now}
                          ORDER BY available_at_utc
                          LIMIT 1
                          FOR UPDATE SKIP LOCKED
                          """)
                .ToListAsync(ct)).SingleOrDefault();
            if (message is null) return false;

            messageId = message.Id;
            messageType = message.Type;
            try
            {
                var handler = scope.ServiceProvider.GetServices<IOutboxHandler>().SingleOrDefault(h => h.Type == message.Type)
                    ?? throw new InvalidOperationException($"'{message.Type}' türü için outbox işleyicisi yok.");
                await handler.HandleAsync(message, ct);

                message.MarkProcessed(clock.GetUtcNow().UtcDateTime);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return true;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                await tx.RollbackAsync(CancellationToken.None);
                failure = ex;
            }
        }

        await RecordFailureAsync(messageId, messageType, failure, ct);
        return true;
    }

    private async Task RecordFailureAsync(Guid messageId, string type, Exception failure, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = await db.OutboxMessages.SingleOrDefaultAsync(m => m.Id == messageId, ct);
        if (message is null || message.ProcessedAtUtc is not null) return;

        message.MarkFailedAttempt($"{failure.GetType().Name}: {failure.Message}", clock.GetUtcNow().UtcDateTime,
            options.Value.MaxAttempts);
        await db.SaveChangesAsync(ct);

        if (message.FailedAtUtc is not null)
            LogGaveUp(failure, messageId, type, message.Attempts);
        else
            LogRetry(failure, messageId, type, message.Attempts, message.AvailableAtUtc);
    }

    [LoggerMessage(EventId = 4400, Level = LogLevel.Warning,
        Message = "Outbox message {MessageId} ({Type}) failed on attempt {Attempts}; retry at {RetryAtUtc:O}")]
    private partial void LogRetry(Exception ex, Guid messageId, string type, int attempts, DateTime retryAtUtc);

    [LoggerMessage(EventId = 4401, Level = LogLevel.Error,
        Message = "Outbox message {MessageId} ({Type}) gave up after {Attempts} attempts")]
    private partial void LogGaveUp(Exception ex, Guid messageId, string type, int attempts);
}
