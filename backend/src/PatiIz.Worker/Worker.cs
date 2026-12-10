using Microsoft.Extensions.Options;
using PatiIz.Application.Cases;
using PatiIz.Application.Retention;
using PatiIz.Infrastructure.Outbox;

namespace PatiIz.Worker;

/// <summary>
/// Outbox kuyruğunu boşaltır; kuyruk boşken <c>Outbox:PollIntervalSeconds</c> kadar bekler.
/// Her turda kalp atışı dosyasını günceller (Compose sağlık kontrolü).
/// </summary>
public sealed partial class OutboxWorker(
    OutboxProcessor processor,
    IOptions<OutboxOptions> options,
    Heartbeat heartbeat,
    ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(1, options.Value.PollIntervalSeconds));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = await processor.ProcessPendingAsync(100, stoppingToken);
                heartbeat.Beat();
                if (processed == 0) await Task.Delay(idle, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Örn. veritabanı geçici olarak yok: döngü ölmez, biraz bekleyip yeniden dener.
                LogLoopFailed(ex);
                await Task.Delay(idle * 3, stoppingToken);
            }
        }
    }

    [LoggerMessage(EventId = 4500, Level = LogLevel.Error, Message = "Outbox loop failed; retrying")]
    private partial void LogLoopFailed(Exception ex);
}

/// <summary>
/// Veri yaşam döngüsü (saklama süreleri) ve eski ilan (hatırlatma/arşiv) işlerini <c>Retention:IntervalMinutes</c>
/// aralıkla çalıştırır. Biri hata verirse diğeri yine çalışır.
/// </summary>
public sealed partial class RetentionWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<RetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, configuration.GetValue("Retention:IntervalMinutes", 60)));
        // İlk çalışma açılıştan kısa süre sonra; sonra periyodik.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RetentionService>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogRunFailed(ex);
            }
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<StaleCaseService>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogStaleRunFailed(ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(EventId = 4501, Level = LogLevel.Error, Message = "Retention run failed")]
    private partial void LogRunFailed(Exception ex);

    [LoggerMessage(EventId = 4502, Level = LogLevel.Error, Message = "Stale case run failed")]
    private partial void LogStaleRunFailed(Exception ex);
}

/// <summary>Sağlık kontrolü için dosya kalp atışı: Compose, dosyanın son 2 dakikada güncellendiğini kontrol eder.</summary>
public sealed class Heartbeat(IConfiguration configuration)
{
    private readonly string _path = configuration.GetValue("Worker:HeartbeatFile", Path.Combine(Path.GetTempPath(), "patiiz-worker.heartbeat"))!;

    public void Beat()
    {
        try { File.WriteAllText(_path, DateTime.UtcNow.ToString("O")); }
        catch (IOException) { /* sağlık kontrolü bir sonraki turda yakalar */ }
    }
}
