using System.Text.Json;

namespace PatiIz.Application.Outbox;

/// <summary>
/// Transactional outbox kaydı. İş verisiyle aynı SaveChanges/transaction içinde yazılır;
/// worker <c>FOR UPDATE SKIP LOCKED</c> ile alıp işler. Yük yalnız kimlik içerir:
/// iletişim bilgisi, token veya e-posta metni outbox'a yazılmaz.
/// </summary>
public sealed class OutboxMessage
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private OutboxMessage() { } // EF Core

    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime AvailableAtUtc { get; private set; }
    public DateTime? ProcessedAtUtc { get; private set; }

    /// <summary>Deneme sınırı aşıldığında dolar; mesaj bir daha alınmaz (log + inceleme).</summary>
    public DateTime? FailedAtUtc { get; private set; }

    public int Attempts { get; private set; }
    public string? LastError { get; private set; }

    public static OutboxMessage Create<T>(T payload, DateTime nowUtc, DateTime? availableAtUtc = null)
        where T : IOutboxPayload => new()
        {
            Id = Guid.CreateVersion7(),
            Type = T.Type,
            Payload = JsonSerializer.Serialize(payload, Json),
            CreatedAtUtc = nowUtc,
            AvailableAtUtc = availableAtUtc ?? nowUtc,
        };

    public T Read<T>() where T : IOutboxPayload =>
        JsonSerializer.Deserialize<T>(Payload, Json) ?? throw new InvalidOperationException($"Boş outbox yükü: {Type}");

    public void MarkProcessed(DateTime nowUtc) => ProcessedAtUtc = nowUtc;

    public void MarkFailedAttempt(string error, DateTime nowUtc, int maxAttempts)
    {
        Attempts++;
        LastError = error.Length > 2000 ? error[..2000] : error;
        if (Attempts >= maxAttempts)
        {
            FailedAtUtc = nowUtc;
            return;
        }
        // Üstel geri çekilme: 10 sn, 20 sn, 40 sn … en fazla 1 saat.
        var delay = TimeSpan.FromSeconds(Math.Min(10 * Math.Pow(2, Attempts - 1), 3600));
        AvailableAtUtc = nowUtc + delay;
    }
}

public interface IOutboxPayload
{
    static abstract string Type { get; }
}

/// <summary>Bir mesaj türünü işler. İşleyici aynı transaction içinde çalışır; hata fırlatırsa her şey geri alınır.</summary>
public interface IOutboxHandler
{
    string Type { get; }
    Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken);
}

/// <summary>Tür adını yük kaydından alan kolaylık tabanı.</summary>
public abstract class OutboxHandler<T> : IOutboxHandler where T : IOutboxPayload
{
    public string Type => T.Type;

    public Task HandleAsync(OutboxMessage message, CancellationToken cancellationToken) =>
        HandleAsync(message.Read<T>(), cancellationToken);

    protected abstract Task HandleAsync(T payload, CancellationToken cancellationToken);
}

/// <summary>Yeni ihbar geldi: sahibe anında bildirim veya 15 dakikalık özete ekleme.</summary>
public sealed record SightingSubmitted(Guid CaseId, Guid SightingId) : IOutboxPayload
{
    public static string Type => "sighting.submitted";
}

/// <summary>Özet penceresi doldu: bekleyen ihbarlar tek e-postada gönderilir.</summary>
public sealed record SightingDigestDue(Guid CaseId) : IOutboxPayload
{
    public static string Type => "sighting.digest";
}

/// <summary>DB commit'inden sonra nesne deposundan silinecek görsel (değiştirilen fotoğraf, saklama süresi, hesap silme).</summary>
public sealed record MediaObjectDeletion(string StorageKey) : IOutboxPayload
{
    public static string Type => "media.delete";
}

/// <summary>
/// Hesap silmede kimlik sağlayıcıdaki (Keycloak) kullanıcının silinmesi. Yalnız pseudonim `sub` taşır.
/// API commit'ten hemen sonra dener; başarısızsa worker yeniden dener.
/// </summary>
public sealed record IdentityAccountDeletion(string Subject) : IOutboxPayload
{
    public static string Type => "account.identity-delete";
}

/// <summary>Uzun süre onaylanmayan ilan için sahibe "hâlâ güncel mi?" hatırlatması.</summary>
/// <param name="ActiveSinceUtc">Hatırlatmanın ait olduğu onay dönemi; sahip arada onayladıysa e-posta gönderilmez.</param>
public sealed record StaleCaseReminderDue(Guid CaseId, DateTime ActiveSinceUtc) : IOutboxPayload
{
    public static string Type => "case.stale-reminder";
}

/// <summary>İlan arşive alındı: sahibe yeniden açma bağlantısıyla bilgi.</summary>
public sealed record CaseArchivedNotice(Guid CaseId) : IOutboxPayload
{
    public static string Type => "case.archived";
}

/// <summary>Moderatör ilanı kaldırdı: sahibe gerekçeyle bilgi.</summary>
public sealed record CaseRemovedNotice(Guid CaseId) : IOutboxPayload
{
    public static string Type => "case.removed";
}
