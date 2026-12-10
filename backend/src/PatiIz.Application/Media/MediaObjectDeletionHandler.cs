using PatiIz.Application.Abstractions;
using PatiIz.Application.Outbox;

namespace PatiIz.Application.Media;

/// <summary>
/// DB kaydı commit olduktan sonra nesneyi depodan siler. Silme başarısız olursa outbox mesajı
/// geri çekilmeyle yeniden denenir; nesne zaten yoksa S3 silmesi başarılı sayılır (idempotent).
/// </summary>
public sealed class MediaObjectDeletionHandler(IMediaStorage storage) : OutboxHandler<MediaObjectDeletion>
{
    protected override Task HandleAsync(MediaObjectDeletion payload, CancellationToken ct) =>
        storage.DeleteAsync(payload.StorageKey, ct);
}
