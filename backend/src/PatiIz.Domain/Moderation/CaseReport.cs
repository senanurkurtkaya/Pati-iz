using PatiIz.Domain.Common;

namespace PatiIz.Domain.Moderation;

public enum ReportReason
{
    /// <summary>Sahte ya da dolandırıcılık amaçlı ilan.</summary>
    Fake,
    /// <summary>Uygunsuz içerik veya fotoğraf.</summary>
    Inappropriate,
    /// <summary>Hayvan bulunmuş ama ilan açık.</summary>
    AlreadyFound,
    /// <summary>Aynı hayvan için mükerrer ilan.</summary>
    Duplicate,
    Other,
}

public enum ReportResolution
{
    /// <summary>Moderatör ilanı uygun buldu.</summary>
    Dismissed,
    /// <summary>İlan kaldırıldı.</summary>
    CaseRemoved,
}

/// <summary>
/// Ziyaretçinin bir ilanı moderatöre bildirmesi. Bildirenin kimliği, IP'si veya iletişim bilgisi saklanmaz.
/// </summary>
public sealed class CaseReport
{
    public const int NoteMaxLength = 500;
    public const int ModeratorSubMaxLength = 255;

    private CaseReport() { } // EF Core

    public Guid Id { get; private set; }
    public Guid CaseId { get; private set; }
    public ReportReason Reason { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public ReportResolution? Resolution { get; private set; }
    public string? ResolvedBySub { get; private set; }

    public bool IsPending => ResolvedAtUtc is null;

    public static CaseReport Submit(Guid id, Guid caseId, ReportReason reason, string? note, DateTime nowUtc)
    {
        if (!Enum.IsDefined(reason))
            throw new DomainRuleException("report.reason", "Bir bildirim nedeni seçin.");
        note = note?.Trim();
        if (string.IsNullOrEmpty(note)) note = null;
        if (note is { Length: > NoteMaxLength })
            throw new DomainRuleException("report.note", $"Açıklama en fazla {NoteMaxLength} karakter olabilir.");
        if (reason == ReportReason.Other && note is null)
            throw new DomainRuleException("report.note", "'Diğer' nedeni için kısa bir açıklama yazın.");

        return new CaseReport { Id = id, CaseId = caseId, Reason = reason, Note = note, CreatedAtUtc = nowUtc };
    }

    public void Resolve(ReportResolution resolution, string moderatorSub, DateTime nowUtc)
    {
        if (!IsPending) return; // aynı bildirim iki kez kapatılırsa ilk karar kalır
        Resolution = resolution;
        ResolvedBySub = moderatorSub;
        ResolvedAtUtc = nowUtc;
    }
}
