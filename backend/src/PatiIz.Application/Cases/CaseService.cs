using Microsoft.EntityFrameworkCore;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Common;
using PatiIz.Application.Media;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Media;
using PatiIz.Domain.Sightings;
using Microsoft.Extensions.Options;

namespace PatiIz.Application.Cases;

public sealed record OpenCaseCommand(
    string PetName,
    Species Species,
    string? Description,
    DateTime LastSeenAtUtc,
    double Latitude,
    double Longitude,
    string AreaName,
    bool ListedPublicly = true,
    string? ContactPhone = null,
    string? ContactEmail = null,
    bool ContactConsent = false);

/// <param name="Version">İstemcinin düzenlemeye başlarken gördüğü sürüm (xmin).</param>
public sealed record UpdateCaseCommand(
    string PetName,
    string? Description,
    DateTime LastSeenAtUtc,
    double Latitude,
    double Longitude,
    string AreaName,
    uint Version);

public sealed class CaseService(
    IAppDbContext db,
    IImageProcessor imageProcessor,
    IMediaStorage storage,
    MediaUploadCoordinator uploads,
    IOptions<StaleCaseOptions> staleOptions,
    TimeProvider clock)
{
    /// <summary>Public sayfada yaklaşık konumun etrafında gösterilecek daire yarıçapı.</summary>
    public const int PublicRadiusMeters = 750;

    public async Task<OwnerCaseModel> OpenAsync(
        string ownerSub, OpenCaseCommand command, ImageUpload? photo, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var searchCase = SearchCase.Open(
            Guid.CreateVersion7(), ownerSub, command.PetName, command.Species, command.Description,
            command.LastSeenAtUtc, GeoLocation.Create(command.Latitude, command.Longitude),
            command.AreaName, now);
        searchCase.SetPublicListing(command.ListedPublicly);
        searchCase.SetContact(command.ContactPhone, command.ContactEmail, command.ContactConsent, now);

        db.Cases.Add(searchCase);

        if (photo is null)
        {
            await db.SaveChangesAsync(ct);
        }
        else
        {
            // Önce doğrula: geçersiz dosya depoya hiç gitmez.
            var image = await imageProcessor.ProcessAsync(photo, ct);
            var media = MediaAsset.ForCase(
                Guid.CreateVersion7(), searchCase.Id, image.ContentType, image.Bytes.Length, image.Width, image.Height, now);
            db.MediaAssets.Add(media);
            await uploads.StoreThenPersistAsync(media.StorageKey, image, token => db.SaveChangesAsync(token), ct);
        }

        return await GetForOwnerAsync(searchCase.Id, ownerSub, ct);
    }

    public async Task<IReadOnlyList<OwnerCaseModel>> ListMineAsync(string ownerSub, CancellationToken ct) =>
        await ProjectOwner(db.Cases.AsNoTracking()
                .Where(c => c.OwnerSub == ownerSub)
                .OrderByDescending(c => c.CreatedAtUtc))
            .ToListAsync(ct);

    public async Task<OwnerCaseModel> GetForOwnerAsync(Guid caseId, string ownerSub, CancellationToken ct) =>
        await ProjectOwner(db.Cases.AsNoTracking().Where(c => c.Id == caseId && c.OwnerSub == ownerSub))
            .SingleOrDefaultAsync(ct)
        ?? throw CaseNotFound();

    public async Task<OwnerCaseModel> ChangeStatusAsync(Guid caseId, string ownerSub, CaseStatus status, CancellationToken ct)
    {
        var searchCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == caseId && c.OwnerSub == ownerSub, ct)
            ?? throw CaseNotFound();

        searchCase.ChangeStatus(status, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return await GetForOwnerAsync(caseId, ownerSub, ct);
    }

    /// <summary>
    /// Metin ve konum güncellemesi. İstemcinin gördüğü sürüm güncel değilse 409; okuma ile yazma
    /// arasındaki yarış da xmin kontrolüyle 409 olur (UPDATE ... WHERE xmin = @version).
    /// </summary>
    public async Task<OwnerCaseModel> UpdateAsync(Guid caseId, string ownerSub, UpdateCaseCommand command, CancellationToken ct)
    {
        var searchCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == caseId && c.OwnerSub == ownerSub, ct)
            ?? throw CaseNotFound();
        if (searchCase.Version != command.Version)
            throw new ConcurrencyConflictException("İlan siz düzenlerken değişti. Sayfayı yenileyip tekrar deneyin.");

        searchCase.UpdateDetails(
            command.PetName, command.Description, command.AreaName, command.LastSeenAtUtc,
            GeoLocation.Create(command.Latitude, command.Longitude), clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return await GetForOwnerAsync(caseId, ownerSub, ct);
    }

    /// <summary>
    /// İlan fotoğrafını değiştirir: yeni görsel depoya yazılır → eski kayıt silinip yenisi eklenir (tek transaction)
    /// → eski nesnenin silinmesi aynı transaction'da outbox'a yazılır ve commit'ten sonra worker tarafından yapılır.
    /// DB adımı başarısız olursa yeni nesne silinir; eski fotoğraf yerinde kalır.
    /// </summary>
    public async Task<OwnerCaseModel> ReplacePhotoAsync(Guid caseId, string ownerSub, ImageUpload photo, CancellationToken ct)
    {
        var searchCase = await db.Cases.AsNoTracking().SingleOrDefaultAsync(c => c.Id == caseId && c.OwnerSub == ownerSub, ct)
            ?? throw CaseNotFound();
        searchCase.EnsureEditable();

        var image = await imageProcessor.ProcessAsync(photo, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var media = MediaAsset.ForCase(
            Guid.CreateVersion7(), caseId, image.ContentType, image.Bytes.Length, image.Width, image.Height, now);

        await uploads.StoreThenPersistAsync(media.StorageKey, image, async token =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(token);
            // Vakayı kilitle: eşzamanlı kapatma veya iki fotoğraf değişikliği sırayla işlenir.
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM search_cases WHERE id = {caseId} AND status = 'Open' FOR UPDATE", token);
            if (!await db.Cases.AnyAsync(c => c.Id == caseId && c.Status == CaseStatus.Open, token))
                throw new CaseNotOpenException();

            var old = await db.MediaAssets.SingleOrDefaultAsync(m => m.CaseId == caseId, token);
            if (old is not null)
            {
                db.MediaAssets.Remove(old);
                db.OutboxMessages.Add(OutboxMessage.Create(new MediaObjectDeletion(old.StorageKey), now));
                await db.SaveChangesAsync(token); // tek-fotoğraf unique index'i için önce silme
            }
            db.MediaAssets.Add(media);
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return true;
        }, ct);

        return await GetForOwnerAsync(caseId, ownerSub, ct);
    }

    /// <summary>İlanın herkese açık "Kayıp ilanları" listesinde görünüp görünmeyeceği.</summary>
    public async Task<OwnerCaseModel> SetPublicListingAsync(Guid caseId, string ownerSub, bool listed, CancellationToken ct)
    {
        var searchCase = await LoadOwnedAsync(caseId, ownerSub, ct);
        searchCase.SetPublicListing(listed);
        await db.SaveChangesAsync(ct);
        return await GetForOwnerAsync(caseId, ownerSub, ct);
    }

    /// <summary>Herkese açık iletişim bilgisi (açık rızayla). İkisi de boşsa bilgi ve rıza silinir.</summary>
    public async Task<OwnerCaseModel> SetContactAsync(
        Guid caseId, string ownerSub, string? phone, string? email, bool consent, CancellationToken ct)
    {
        var searchCase = await LoadOwnedAsync(caseId, ownerSub, ct);
        searchCase.SetContact(phone, email, consent, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return await GetForOwnerAsync(caseId, ownerSub, ct);
    }

    /// <summary>"Hâlâ arıyorum": açık ilanın süresini yeniler, arşivlenmiş ilanı yeniden yayına alır.</summary>
    public async Task<OwnerCaseModel> ConfirmStillSearchingAsync(Guid caseId, string ownerSub, CancellationToken ct)
    {
        var searchCase = await LoadOwnedAsync(caseId, ownerSub, ct);
        searchCase.ConfirmStillSearching(clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return await GetForOwnerAsync(caseId, ownerSub, ct);
    }

    private async Task<SearchCase> LoadOwnedAsync(Guid caseId, string ownerSub, CancellationToken ct) =>
        await db.Cases.SingleOrDefaultAsync(c => c.Id == caseId && c.OwnerSub == ownerSub, ct) ?? throw CaseNotFound();

    public async Task<OwnerCaseModel> SetSightingNotificationsAsync(Guid caseId, string ownerSub, bool enabled, CancellationToken ct)
    {
        var searchCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == caseId && c.OwnerSub == ownerSub, ct)
            ?? throw CaseNotFound();
        searchCase.SetSightingNotifications(enabled);
        await db.SaveChangesAsync(ct);
        return await GetForOwnerAsync(caseId, ownerSub, ct);
    }

    public async Task<PublicCaseModel> GetPublicAsync(string publicId, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw PublicCaseNotFound();

        var row = await db.Cases.AsNoTracking()
            .Where(c => c.PublicId == publicId && c.Status != CaseStatus.Removed)
            .Select(c => new
            {
                c.PublicId, c.PetName, c.Species, c.Description, c.LastSeenAtUtc, c.AreaName,
                c.LastSeenLocation, c.Status, c.ClosedAtUtc,
                HasContact = c.Status == CaseStatus.Open && c.ContactConsentAtUtc != null
                             && (c.ContactPhone != null || c.ContactEmail != null),
                Views = db.CaseViewCounters.Where(v => v.CaseId == c.Id).Select(v => v.Views).FirstOrDefault(),
                PhotoId = db.MediaAssets.Where(m => m.CaseId == c.Id).Select(m => (Guid?)m.Id).FirstOrDefault(),
            })
            .SingleOrDefaultAsync(ct) ?? throw PublicCaseNotFound();

        var (lat, lon) = GeoLocation.Approximate(row.LastSeenLocation);
        return new PublicCaseModel(
            row.PublicId, row.PetName, row.Species, row.Description, row.LastSeenAtUtc, row.AreaName,
            new GeoPointModel(lat, lon), PublicRadiusMeters, row.Status, row.ClosedAtUtc, row.PhotoId,
            row.Views, row.HasContact);
    }

    /// <summary>
    /// Sahibin rızayla paylaştığı iletişim bilgisi. Sayfa HTML'ine gömülmez; ziyaretçi "Göster"e basınca bu uçtan,
    /// IP başına sınırlı olarak alınır (toplu numara toplamayı zorlaştırır). Yalnız açık ilanda döner.
    /// </summary>
    public async Task<PublicContactModel> GetPublicContactAsync(string publicId, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw PublicCaseNotFound();
        var contact = await db.Cases.AsNoTracking()
            .Where(c => c.PublicId == publicId && c.Status == CaseStatus.Open && c.ContactConsentAtUtc != null
                        && (c.ContactPhone != null || c.ContactEmail != null))
            .Select(c => new PublicContactModel(c.ContactPhone, c.ContactEmail))
            .SingleOrDefaultAsync(ct);
        return contact ?? throw new NotFoundException("Bu ilanda paylaşılmış bir iletişim bilgisi yok.");
    }

    /// <summary>
    /// Görüntülenme sayacını bir artırır (tek SQL upsert; vaka satırına ve sürümüne dokunmaz).
    /// Aynı tarayıcıdan tekrarlar istemcide, otomatik istekler IP başına hız sınırıyla elenir. Kaldırılmış ilan sayılmaz.
    /// </summary>
    public async Task RecordViewAsync(string publicId, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw PublicCaseNotFound();
        var affected = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO case_view_counters (case_id, views)
            SELECT id, 1 FROM search_cases WHERE public_id = {publicId} AND status <> 'Removed'
            ON CONFLICT (case_id) DO UPDATE SET views = case_view_counters.views + 1
            """, ct);
        if (affected == 0) throw PublicCaseNotFound();
    }

    /// <summary>
    /// Herkese açık medya: yalnızca publicId ile bulunan vakanın ilan fotoğrafı döner.
    /// Sorgu MediaAsset.CaseId üzerinden kurulduğu için ihbar fotoğrafları bu yoldan erişilemez.
    /// </summary>
    public async Task<MediaContent> GetPublicPhotoAsync(string publicId, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw PublicCaseNotFound();

        var media = await db.MediaAssets.AsNoTracking()
            .Where(m => m.CaseId != null
                        && db.Cases.Any(c => c.Id == m.CaseId && c.PublicId == publicId && c.Status != CaseStatus.Removed))
            .Select(m => new { m.StorageKey, m.ContentType })
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Bu ilanın fotoğrafı yok.");

        return await OpenStoredAsync(storage, media.StorageKey, media.ContentType, ct);
    }

    /// <summary>Moderatör: kaldırılmış ilanlar dahil ilan fotoğrafı (ihbar fotoğrafları değil).</summary>
    public async Task<MediaContent> GetCasePhotoForModeratorAsync(Guid caseId, CancellationToken ct)
    {
        var media = await db.MediaAssets.AsNoTracking()
            .Where(m => m.CaseId == caseId)
            .Select(m => new { m.StorageKey, m.ContentType })
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Bu ilanın fotoğrafı yok.");
        return await OpenStoredAsync(storage, media.StorageKey, media.ContentType, ct);
    }

    internal static async Task<MediaContent> OpenStoredAsync(
        IMediaStorage storage, string key, string contentType, CancellationToken ct)
    {
        var stored = await storage.GetAsync(key, ct)
            ?? throw new NotFoundException("Fotoğraf bulunamadı.");
        return new MediaContent(stored.Content, contentType, stored.Length);
    }

    private IQueryable<OwnerCaseModel> ProjectOwner(IQueryable<SearchCase> query) =>
        query.Select(c => new OwnerCaseModel(
            c.Id,
            c.PublicId,
            c.PetName,
            c.Species,
            c.Description,
            c.LastSeenAtUtc,
            GeoPointModel.From(c.LastSeenLocation),
            c.AreaName,
            c.Status,
            c.CreatedAtUtc,
            c.ClosedAtUtc,
            db.MediaAssets.Where(m => m.CaseId == c.Id).Select(m => (Guid?)m.Id).FirstOrDefault(),
            db.Sightings.Count(s => s.CaseId == c.Id),
            db.Sightings.Count(s => s.CaseId == c.Id && s.Status == SightingStatus.Pending),
            c.NotifyOnNewSightings,
            c.Version,
            c.ListedPublicly,
            c.ContactPhone,
            c.ContactEmail,
            db.CaseViewCounters.Where(v => v.CaseId == c.Id).Select(v => v.Views).FirstOrDefault(),
            c.Status == CaseStatus.Open ? c.ActiveSinceUtc.AddDays(staleOptions.Value.ArchiveAfterDays) : (DateTime?)null,
            c.RemovalReason));

    internal static NotFoundException CaseNotFound() => new("Vaka bulunamadı.");
    internal static NotFoundException PublicCaseNotFound() => new("İlan bulunamadı.");
}
