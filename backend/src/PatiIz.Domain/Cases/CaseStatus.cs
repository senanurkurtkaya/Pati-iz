namespace PatiIz.Domain.Cases;

public enum CaseStatus
{
    Open,
    /// <summary>Sahip hayvanı buldu.</summary>
    Found,
    /// <summary>Sahip ilanı kapattı.</summary>
    Closed,
    /// <summary>Uzun süre onaylanmadığı için listeden ve aramadan düştü; sahip yeniden açabilir.</summary>
    Archived,
    /// <summary>Moderatör kaldırdı; herkese açık sayfa 404 döner. Yalnız moderatör geri alabilir.</summary>
    Removed,
}
