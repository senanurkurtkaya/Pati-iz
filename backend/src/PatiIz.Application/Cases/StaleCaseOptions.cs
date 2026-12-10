namespace PatiIz.Application.Cases;

/// <summary>Uzun süre onaylanmayan açık ilanlar: hatırlatma ve arşiv eşikleri.</summary>
public sealed class StaleCaseOptions
{
    public const string SectionName = "StaleCases";

    /// <summary>Son onaydan bu kadar gün sonra sahibe "ilanınız hâlâ güncel mi?" e-postası gider.</summary>
    public int ReminderAfterDays { get; set; } = 60;

    /// <summary>Son onaydan bu kadar gün sonra ilan arşive alınır (listeden ve aramadan düşer, silinmez).</summary>
    public int ArchiveAfterDays { get; set; } = 90;

    public int BatchSize { get; set; } = 200;
}
