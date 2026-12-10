namespace PatiIz.Application.Notifications;

/// <summary>
/// Vaka başına bildirim durumu: son gönderim zamanı ve hangi ihbara kadar bildirildiği.
/// Eşzamanlı işleyiciler satırı xmin ile korur; çakışan işleyici geri alınır ve outbox onu yeniden dener.
/// </summary>
public sealed class CaseNotificationState
{
    private CaseNotificationState() { } // EF Core

    public CaseNotificationState(Guid caseId) => CaseId = caseId;

    public Guid CaseId { get; private set; }
    public DateTime? LastSentAtUtc { get; private set; }

    /// <summary>Bu ana kadar oluşturulan ihbarlar sahibe bildirildi.</summary>
    public DateTime? NotifiedThroughUtc { get; private set; }

    /// <summary>Planlanmış bir özet varsa zamanı; yeni özet planlanmaz, ihbar ona eklenir.</summary>
    public DateTime? DigestDueAtUtc { get; private set; }

    public uint Version { get; private set; }

    public bool IsDigestScheduled => DigestDueAtUtc is not null;

    public bool CanSendImmediately(DateTime nowUtc, TimeSpan window) =>
        DigestDueAtUtc is null && (LastSentAtUtc is null || nowUtc - LastSentAtUtc.Value >= window);

    public void RecordSent(DateTime nowUtc, DateTime notifiedThroughUtc)
    {
        LastSentAtUtc = nowUtc;
        NotifiedThroughUtc = notifiedThroughUtc;
        DigestDueAtUtc = null;
    }

    /// <summary>Özet, son gönderimden bir pencere sonrasına planlanır.</summary>
    public DateTime ScheduleDigest(DateTime nowUtc, TimeSpan window)
    {
        DigestDueAtUtc = (LastSentAtUtc ?? nowUtc) + window;
        return DigestDueAtUtc.Value;
    }

    public void ClearDigest() => DigestDueAtUtc = null;
}
