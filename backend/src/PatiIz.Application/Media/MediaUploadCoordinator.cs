using Microsoft.Extensions.Logging;
using PatiIz.Application.Abstractions;

namespace PatiIz.Application.Media;

/// <summary>
/// Nesne deposu ile veritabanı arasında dağıtık işlem olmadığı için sıralamayı yönetir:
/// 1) görsel depoya yazılır, 2) DB kaydı kalıcı hâle getirilir,
/// 3) DB adımı başarısız olursa nesne silinmeye çalışılır; silme de başarısız olursa anahtar loglanır.
/// DB adımı istemci iptalinden bağımsız çalışır: commit olduktan sonra bağlantının kopması görseli sildirmez.
/// </summary>
public sealed partial class MediaUploadCoordinator(IMediaStorage storage, ILogger<MediaUploadCoordinator> logger)
{
    public async Task<T> StoreThenPersistAsync<T>(
        string storageKey,
        ProcessedImage image,
        Func<CancellationToken, Task<T>> persist,
        CancellationToken requestAborted)
    {
        using (var stream = new MemoryStream(image.Bytes, writable: false))
        {
            try
            {
                await storage.PutAsync(storageKey, stream, image.ContentType, requestAborted);
            }
            catch
            {
                // Put iptal edildiyse nesne yazılmış olabilir; yetim bırakmamak için temizlemeyi dene.
                await TryDeleteAsync(storageKey);
                throw;
            }
        }

        try
        {
            // Bilerek CancellationToken.None: commit sonucu belirsiz kalmasın.
            return await persist(CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogPersistFailed(ex, storageKey);
            await TryDeleteAsync(storageKey);
            throw;
        }
    }

    private async Task TryDeleteAsync(string storageKey)
    {
        try
        {
            await storage.DeleteAsync(storageKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogOrphanedObject(ex, storageKey);
        }
    }

    [LoggerMessage(EventId = 4100, Level = LogLevel.Warning,
        Message = "Media persist failed after upload; compensating delete for {StorageKey}")]
    private partial void LogPersistFailed(Exception ex, string storageKey);

    [LoggerMessage(EventId = 4101, Level = LogLevel.Error,
        Message = "Orphaned media object could not be deleted. StorageKey={StorageKey}")]
    private partial void LogOrphanedObject(Exception ex, string storageKey);
}
