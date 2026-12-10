using NetTopologySuite.Geometries;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;

namespace PatiIz.Domain.Sightings;

/// <summary>
/// Hesabı olmayan birinin bir vakaya bıraktığı ihbar. İletişim bilgisi isteğe bağlıdır,
/// yalnız açık rızayla alınır ve yalnız vaka sahibine gösterilir.
/// </summary>
public sealed class Sighting
{
    public const int NoteMaxLength = 1000;
    public const int ReporterContactMaxLength = 120;

    private Sighting() { } // EF Core

    public Guid Id { get; private set; }
    public Guid CaseId { get; private set; }
    public DateTime SeenAtUtc { get; private set; }

    /// <summary>Tam konum. Saklama süresi dolunca silinir (null).</summary>
    public Point? Location { get; private set; }

    public string? Note { get; private set; }
    public SightingStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>İhbarcının isteğe bağlı telefonu veya e-postası. Yalnız vaka sahibi görür.</summary>
    public string? ReporterContact { get; private set; }

    /// <summary>İhbarcının iletişim bilgisinin sahibe gösterilmesine rıza verdiği an.</summary>
    public DateTime? ContactConsentAtUtc { get; private set; }

    /// <summary>Konum ve fotoğraf saklama süresi dolduğu için silindiğinde dolar.</summary>
    public DateTime? LocationErasedAtUtc { get; private set; }

    /// <summary>
    /// Vaka açıksa ihbar oluşturur. Bu kontrol erken ve anlaşılır hata içindir;
    /// eşzamanlı kapatmaya karşı asıl güvence veritabanı tetikleyicisidir.
    /// </summary>
    public static Sighting Submit(
        Guid id, SearchCase searchCase, DateTime seenAtUtc, Point location, string? note, DateTime nowUtc,
        string? reporterContact = null, bool contactConsent = false)
    {
        searchCase.EnsureAcceptsSightings();
        SearchCase.EnsureUtc(seenAtUtc);
        SearchCase.EnsureWgs84(location);
        if (seenAtUtc > nowUtc.AddMinutes(5))
            throw new DomainRuleException("sighting.seenAt", "Görülme zamanı gelecekte olamaz.");

        var contact = SearchCase.Optional(
            reporterContact, "sighting.contact", "İletişim bilgisi", ReporterContactMaxLength);
        if (contact is not null && !contactConsent)
            throw new DomainRuleException("sighting.contactConsent",
                "İletişim bilgisinin ilan sahibiyle paylaşılmasına onay vermelisiniz.");

        return new Sighting
        {
            Id = id,
            CaseId = searchCase.Id,
            SeenAtUtc = seenAtUtc,
            Location = location,
            Note = SearchCase.Optional(note, "sighting.note", "Açıklama", NoteMaxLength),
            Status = SightingStatus.Pending,
            CreatedAtUtc = nowUtc,
            ReporterContact = contact,
            ContactConsentAtUtc = contact is null ? null : nowUtc,
        };
    }

    /// <summary>Sahip ihbarı inceler: ilgili veya ilgisiz olarak işaretler (vaka kapandıktan sonra da).</summary>
    public void Review(SightingStatus newStatus)
    {
        if (newStatus is not (SightingStatus.Relevant or SightingStatus.Dismissed or SightingStatus.Pending))
            throw new DomainRuleException("sighting.status", "Geçersiz ihbar durumu.");
        Status = newStatus;
    }

    /// <summary>Saklama süresi: iletişim bilgisi ve rıza kaydı silinir.</summary>
    public void EraseContact()
    {
        ReporterContact = null;
        ContactConsentAtUtc = null;
    }

    /// <summary>Saklama süresi: tam konum silinir (fotoğraf ayrıca silinir).</summary>
    public void EraseLocation(DateTime nowUtc)
    {
        Location = null;
        LocationErasedAtUtc ??= nowUtc;
    }
}
