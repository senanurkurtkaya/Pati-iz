using NetTopologySuite.Geometries;
using PatiIz.Domain.Common;

namespace PatiIz.Domain.Cases;

public sealed class SearchCase
{
    public const int PetNameMaxLength = 60;
    public const int DescriptionMaxLength = 1000;
    public const int AreaNameMaxLength = 120;

    private SearchCase() { } // EF Core

    public Guid Id { get; private set; }
    public string PublicId { get; private set; } = null!;
    public Guid OwnerId { get; private set; }
    public string PetName { get; private set; } = null!;
    public Species Species { get; private set; }
    public string? Description { get; private set; }
    public DateTime LastSeenAtUtc { get; private set; }

    /// <summary>Tam konum. Yalnızca sahibine gösterilir.</summary>
    public Point LastSeenLocation { get; private set; } = null!;

    /// <summary>Herkese açık sayfada gösterilen semt/mahalle bilgisi (ev adresi değil).</summary>
    public string AreaName { get; private set; } = null!;

    public CaseStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }

    public bool IsOpen => Status == CaseStatus.Open;

    public static SearchCase Open(
        Guid id,
        Guid ownerId,
        string petName,
        Species species,
        string? description,
        DateTime lastSeenAtUtc,
        Point lastSeenLocation,
        string areaName,
        DateTime nowUtc)
    {
        petName = Required(petName, "case.petName", "Hayvanın adı", PetNameMaxLength);
        areaName = Required(areaName, "case.areaName", "Semt veya mahalle", AreaNameMaxLength);
        description = Optional(description, "case.description", "Açıklama", DescriptionMaxLength);

        if (!Enum.IsDefined(species))
            throw new DomainRuleException("case.species", "Tür kedi veya köpek olmalı.");
        EnsureUtc(lastSeenAtUtc);
        if (lastSeenAtUtc > nowUtc.AddMinutes(5))
            throw new DomainRuleException("case.lastSeenAt", "Son görülme zamanı gelecekte olamaz.");
        EnsureWgs84(lastSeenLocation);

        return new SearchCase
        {
            Id = id,
            PublicId = PublicIdGenerator.New(),
            OwnerId = ownerId,
            PetName = petName,
            Species = species,
            Description = description,
            LastSeenAtUtc = lastSeenAtUtc,
            LastSeenLocation = lastSeenLocation,
            AreaName = areaName,
            Status = CaseStatus.Open,
            CreatedAtUtc = nowUtc,
        };
    }

    /// <summary>
    /// Sahip açık vakayı Found (bulundu) veya Closed (kapatıldı) durumuna geçirir.
    /// Vakalar silinmez; kapatılan vaka geri açılmaz.
    /// </summary>
    public void ChangeStatus(CaseStatus newStatus, DateTime nowUtc)
    {
        if (newStatus == CaseStatus.Open)
            throw new DomainRuleException("case.status", "Vaka yeniden açılamaz.");
        if (!Enum.IsDefined(newStatus))
            throw new DomainRuleException("case.status", "Geçersiz vaka durumu.");
        if (!IsOpen)
            throw new CaseNotOpenException();

        Status = newStatus;
        ClosedAtUtc = nowUtc;
    }

    public void EnsureAcceptsSightings()
    {
        if (!IsOpen) throw new CaseNotOpenException();
    }

    internal static string Required(string? value, string code, string label, int maxLength)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value))
            throw new DomainRuleException(code, $"{label} zorunlu.");
        if (value.Length > maxLength)
            throw new DomainRuleException(code, $"{label} en fazla {maxLength} karakter olabilir.");
        return value;
    }

    internal static string? Optional(string? value, string code, string label, int maxLength)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        if (value.Length > maxLength)
            throw new DomainRuleException(code, $"{label} en fazla {maxLength} karakter olabilir.");
        return value;
    }

    internal static void EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Zamanlar UTC olarak verilmeli.", nameof(value));
    }

    internal static void EnsureWgs84(Point point)
    {
        if (point.SRID != GeoLocation.Srid)
            throw new ArgumentException("Konum WGS84 (SRID 4326) olmalı.", nameof(point));
    }
}
