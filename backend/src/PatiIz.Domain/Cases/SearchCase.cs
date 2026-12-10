using NetTopologySuite.Geometries;
using PatiIz.Domain.Common;

namespace PatiIz.Domain.Cases;

public sealed class SearchCase
{
    public const int PetNameMaxLength = 60;
    public const int DescriptionMaxLength = 1000;
    public const int AreaNameMaxLength = 120;
    public const int ContactPhoneMaxLength = 16;   // E.164: + ve en fazla 15 rakam
    public const int ContactEmailMaxLength = 254;
    public const int RemovalReasonMaxLength = 500;
    /// <summary>OIDC `sub` için üst sınır (Keycloak kimlikleri UUID, ancak federasyonda daha uzun olabilir).</summary>
    public const int OwnerSubMaxLength = 255;

    private SearchCase() { } // EF Core

    public Guid Id { get; private set; }
    public string PublicId { get; private set; } = null!;
    /// <summary>Sahibin kimlik sağlayıcıdaki değişmez kimliği (Keycloak `sub`). E-posta değil: e-posta değişebilir.</summary>
    public string OwnerSub { get; private set; } = null!;
    public string PetName { get; private set; } = null!;
    public Species Species { get; private set; }
    public string? Description { get; private set; }
    public DateTime LastSeenAtUtc { get; private set; }

    /// <summary>Tam konum. Yalnızca sahibine gösterilir.</summary>
    public Point LastSeenLocation { get; private set; } = null!;

    /// <summary>Herkese açık sayfada gösterilen semt/mahalle bilgisi (ev adresi değil).</summary>
    public string AreaName { get; private set; } = null!;

    /// <summary>Semt aramasında kullanılan, Türkçe karakterleri sadeleştirilmiş küçük harfli <see cref="AreaName"/>.</summary>
    public string AreaSearchKey { get; private set; } = null!;

    public CaseStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }

    /// <summary>Sahip yeni ihbarlar için e-posta almak istiyor mu? Panelden açılıp kapatılır.</summary>
    public bool NotifyOnNewSightings { get; private set; }

    /// <summary>İlan herkese açık "Kayıp ilanları" listesinde görünsün mü? Kapalıysa yalnız bağlantıyla açılır.</summary>
    public bool ListedPublicly { get; private set; }

    /// <summary>Bulan kişinin sahibe ulaşması için telefon (E.164). Yalnız açık rızayla saklanır.</summary>
    public string? ContactPhone { get; private set; }
    public string? ContactEmail { get; private set; }
    /// <summary>İletişim bilgisinin herkese açık ilanda gösterilmesine verilen açık rızanın zamanı.</summary>
    public DateTime? ContactConsentAtUtc { get; private set; }

    /// <summary>Sahibin ilanı en son "hâlâ arıyorum" diye onayladığı an (açılış, uzatma, yeniden açma).</summary>
    public DateTime ActiveSinceUtc { get; private set; }
    /// <summary>Bu onay döneminde "ilanınız hâlâ güncel mi?" hatırlatması gönderildiyse dolu.</summary>
    public DateTime? StaleReminderSentAtUtc { get; private set; }

    public string? RemovalReason { get; private set; }
    public string? RemovedBySub { get; private set; }

    /// <summary>
    /// İyimser eşzamanlılık sürümü (PostgreSQL xmin). İstemci düzenlerken gördüğü sürümü geri gönderir;
    /// arada başka bir değişiklik olduysa güncelleme reddedilir.
    /// </summary>
    public uint Version { get; private set; }

    public bool IsOpen => Status == CaseStatus.Open;

    public static SearchCase Open(
        Guid id,
        string ownerSub,
        string petName,
        Species species,
        string? description,
        DateTime lastSeenAtUtc,
        Point lastSeenLocation,
        string areaName,
        DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(ownerSub) || ownerSub.Length > OwnerSubMaxLength)
            throw new DomainRuleException("case.owner", "Geçerli bir sahip kimliği gerekli.");
        if (!Enum.IsDefined(species))
            throw new DomainRuleException("case.species", "Tür kedi veya köpek olmalı.");

        var searchCase = new SearchCase
        {
            Id = id,
            PublicId = PublicIdGenerator.New(),
            OwnerSub = ownerSub,
            Species = species,
            Status = CaseStatus.Open,
            CreatedAtUtc = nowUtc,
            ActiveSinceUtc = nowUtc,
            NotifyOnNewSightings = true,
            ListedPublicly = true,
        };
        searchCase.ApplyDetails(petName, description, areaName, lastSeenAtUtc, lastSeenLocation, nowUtc);
        return searchCase;
    }

    /// <summary>Sahip açık vakanın metnini ve konumunu günceller. Kapalı vaka düzenlenemez.</summary>
    public void UpdateDetails(
        string petName, string? description, string areaName, DateTime lastSeenAtUtc, Point lastSeenLocation, DateTime nowUtc)
    {
        EnsureEditable();
        ApplyDetails(petName, description, areaName, lastSeenAtUtc, lastSeenLocation, nowUtc);
    }

    /// <summary>Metin, konum ve ilan fotoğrafı yalnız açık vakada değiştirilebilir.</summary>
    public void EnsureEditable()
    {
        if (!IsOpen) throw new CaseNotOpenException();
    }

    public void SetSightingNotifications(bool enabled) => NotifyOnNewSightings = enabled;

    public void SetPublicListing(bool listed) => ListedPublicly = listed;

    /// <summary>
    /// Herkese açık iletişim bilgisi. İkisi de boşsa bilgi ve rıza silinir. Bilgi verilip rıza verilmezse reddedilir.
    /// </summary>
    public void SetContact(string? phone, string? email, bool consent, DateTime nowUtc)
    {
        EnsureEditable();
        var normalizedPhone = ContactInfo.NormalizePhone(phone);
        var normalizedEmail = ContactInfo.NormalizeEmail(email);
        if (normalizedPhone is null && normalizedEmail is null)
        {
            EraseContact();
            return;
        }
        if (!consent)
            throw new DomainRuleException("case.contactConsent",
                "İletişim bilgilerinizin ilanda gösterilmesi için açık rıza kutusunu işaretleyin.");

        // Bilgi değişmediyse ilk rıza zamanı korunur.
        if (normalizedPhone != ContactPhone || normalizedEmail != ContactEmail || ContactConsentAtUtc is null)
            ContactConsentAtUtc = nowUtc;
        ContactPhone = normalizedPhone;
        ContactEmail = normalizedEmail;
    }

    public void EraseContact()
    {
        ContactPhone = null;
        ContactEmail = null;
        ContactConsentAtUtc = null;
    }

    public bool HasPublicContact => ContactConsentAtUtc is not null && (ContactPhone is not null || ContactEmail is not null);

    private void ApplyDetails(
        string petName, string? description, string areaName, DateTime lastSeenAtUtc, Point lastSeenLocation, DateTime nowUtc)
    {
        petName = Required(petName, "case.petName", "Hayvanın adı", PetNameMaxLength);
        areaName = Required(areaName, "case.areaName", "Semt veya mahalle", AreaNameMaxLength);
        description = Optional(description, "case.description", "Açıklama", DescriptionMaxLength);
        EnsureUtc(lastSeenAtUtc);
        if (lastSeenAtUtc > nowUtc.AddMinutes(5))
            throw new DomainRuleException("case.lastSeenAt", "Son görülme zamanı gelecekte olamaz.");
        EnsureWgs84(lastSeenLocation);

        PetName = petName;
        Description = description;
        AreaName = areaName;
        AreaSearchKey = AreaSearch.Normalize(areaName);
        LastSeenAtUtc = lastSeenAtUtc;
        LastSeenLocation = lastSeenLocation;
    }

    /// <summary>
    /// Sahip açık (veya arşivlenmiş) vakayı Found (bulundu) ya da Closed (kapatıldı) durumuna geçirir.
    /// Vakalar silinmez; bulunan/kapatılan vaka geri açılmaz.
    /// </summary>
    public void ChangeStatus(CaseStatus newStatus, DateTime nowUtc)
    {
        if (newStatus is not (CaseStatus.Found or CaseStatus.Closed))
            throw new DomainRuleException("case.status", "İlan yalnız 'bulundu' ya da 'kapatıldı' olarak işaretlenebilir.");
        if (Status is not (CaseStatus.Open or CaseStatus.Archived))
            throw new CaseNotOpenException();

        Status = newStatus;
        ClosedAtUtc = nowUtc;
    }

    /// <summary>
    /// "Hâlâ arıyorum": açık ilanın süresini yeniler, arşivlenmiş ilanı yeniden açar.
    /// </summary>
    public void ConfirmStillSearching(DateTime nowUtc)
    {
        if (Status is not (CaseStatus.Open or CaseStatus.Archived))
            throw new CaseNotOpenException();
        Status = CaseStatus.Open;
        ClosedAtUtc = null;
        ActiveSinceUtc = nowUtc;
        StaleReminderSentAtUtc = null;
    }

    public void MarkStaleReminderSent(DateTime nowUtc) => StaleReminderSentAtUtc = nowUtc;

    /// <summary>Uzun süre onaylanmayan açık ilan arşive alınır (silinmez).</summary>
    public void Archive(DateTime nowUtc)
    {
        if (!IsOpen) throw new CaseNotOpenException();
        Status = CaseStatus.Archived;
        ClosedAtUtc = nowUtc;
    }

    /// <summary>Moderatör ilanı yayından kaldırır. Bulunmuş/kapatılmış ilanlar da kaldırılabilir.</summary>
    public void RemoveByModerator(string reason, string moderatorSub, DateTime nowUtc)
    {
        if (Status == CaseStatus.Removed)
            throw new DomainRuleException("case.status", "İlan zaten kaldırılmış.");
        RemovalReason = Required(reason, "case.removalReason", "Kaldırma gerekçesi", RemovalReasonMaxLength);
        RemovedBySub = moderatorSub;
        Status = CaseStatus.Removed;
        ClosedAtUtc ??= nowUtc;
    }

    /// <summary>Moderatör kaldırmayı geri alır: ilan açık ve yeni bir onay dönemiyle yayına döner.</summary>
    public void RestoreByModerator(DateTime nowUtc)
    {
        if (Status != CaseStatus.Removed)
            throw new DomainRuleException("case.status", "Yalnız kaldırılmış bir ilan geri alınabilir.");
        RemovalReason = null;
        RemovedBySub = null;
        Status = CaseStatus.Open;
        ClosedAtUtc = null;
        ActiveSinceUtc = nowUtc;
        StaleReminderSentAtUtc = null;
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
