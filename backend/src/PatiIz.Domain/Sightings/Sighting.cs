using NetTopologySuite.Geometries;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;

namespace PatiIz.Domain.Sightings;

/// <summary>
/// Hesabı olmayan birinin bir vakaya bıraktığı ihbar.
/// Bilerek iletişim bilgisi (telefon, e-posta) tutulmaz.
/// </summary>
public sealed class Sighting
{
    public const int NoteMaxLength = 1000;

    private Sighting() { } // EF Core

    public Guid Id { get; private set; }
    public Guid CaseId { get; private set; }
    public DateTime SeenAtUtc { get; private set; }
    public Point Location { get; private set; } = null!;
    public string? Note { get; private set; }
    public SightingStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>
    /// Vaka açıksa ihbar oluşturur. Bu kontrol erken ve anlaşılır hata içindir;
    /// eşzamanlı kapatmaya karşı asıl güvence veritabanı tetikleyicisidir.
    /// </summary>
    public static Sighting Submit(
        Guid id, SearchCase searchCase, DateTime seenAtUtc, Point location, string? note, DateTime nowUtc)
    {
        searchCase.EnsureAcceptsSightings();
        SearchCase.EnsureUtc(seenAtUtc);
        SearchCase.EnsureWgs84(location);
        if (seenAtUtc > nowUtc.AddMinutes(5))
            throw new DomainRuleException("sighting.seenAt", "Görülme zamanı gelecekte olamaz.");

        return new Sighting
        {
            Id = id,
            CaseId = searchCase.Id,
            SeenAtUtc = seenAtUtc,
            Location = location,
            Note = SearchCase.Optional(note, "sighting.note", "Açıklama", NoteMaxLength),
            Status = SightingStatus.Pending,
            CreatedAtUtc = nowUtc,
        };
    }

    /// <summary>Sahip ihbarı inceler: ilgili veya ilgisiz olarak işaretler (vaka kapandıktan sonra da).</summary>
    public void Review(SightingStatus newStatus)
    {
        if (newStatus is not (SightingStatus.Relevant or SightingStatus.Dismissed or SightingStatus.Pending))
            throw new DomainRuleException("sighting.status", "Geçersiz ihbar durumu.");
        Status = newStatus;
    }
}
