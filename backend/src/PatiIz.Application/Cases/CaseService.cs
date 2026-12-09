using Microsoft.EntityFrameworkCore;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Common;
using PatiIz.Application.Media;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Media;
using PatiIz.Domain.Sightings;

namespace PatiIz.Application.Cases;

public sealed record OpenCaseCommand(
    string PetName,
    Species Species,
    string? Description,
    DateTime LastSeenAtUtc,
    double Latitude,
    double Longitude,
    string AreaName);

public sealed class CaseService(
    IAppDbContext db,
    IImageProcessor imageProcessor,
    IMediaStorage storage,
    MediaUploadCoordinator uploads,
    TimeProvider clock)
{
    /// <summary>Public sayfada yaklaşık konumun etrafında gösterilecek daire yarıçapı.</summary>
    public const int PublicRadiusMeters = 750;

    public async Task<OwnerCaseModel> OpenAsync(
        Guid ownerId, OpenCaseCommand command, ImageUpload? photo, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var searchCase = SearchCase.Open(
            Guid.CreateVersion7(), ownerId, command.PetName, command.Species, command.Description,
            command.LastSeenAtUtc, GeoLocation.Create(command.Latitude, command.Longitude),
            command.AreaName, now);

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

        return await GetForOwnerAsync(searchCase.Id, ownerId, ct);
    }

    public async Task<IReadOnlyList<OwnerCaseModel>> ListMineAsync(Guid ownerId, CancellationToken ct) =>
        await ProjectOwner(db.Cases.AsNoTracking()
                .Where(c => c.OwnerId == ownerId)
                .OrderByDescending(c => c.CreatedAtUtc))
            .ToListAsync(ct);

    public async Task<OwnerCaseModel> GetForOwnerAsync(Guid caseId, Guid ownerId, CancellationToken ct) =>
        await ProjectOwner(db.Cases.AsNoTracking().Where(c => c.Id == caseId && c.OwnerId == ownerId))
            .SingleOrDefaultAsync(ct)
        ?? throw CaseNotFound();

    public async Task<OwnerCaseModel> ChangeStatusAsync(Guid caseId, Guid ownerId, CaseStatus status, CancellationToken ct)
    {
        var searchCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == caseId && c.OwnerId == ownerId, ct)
            ?? throw CaseNotFound();

        searchCase.ChangeStatus(status, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return await GetForOwnerAsync(caseId, ownerId, ct);
    }

    public async Task<PublicCaseModel> GetPublicAsync(string publicId, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw PublicCaseNotFound();

        var row = await db.Cases.AsNoTracking()
            .Where(c => c.PublicId == publicId)
            .Select(c => new
            {
                c.PublicId, c.PetName, c.Species, c.Description, c.LastSeenAtUtc, c.AreaName,
                c.LastSeenLocation, c.Status, c.ClosedAtUtc,
                HasPhoto = db.MediaAssets.Any(m => m.CaseId == c.Id),
            })
            .SingleOrDefaultAsync(ct) ?? throw PublicCaseNotFound();

        var (lat, lon) = GeoLocation.Approximate(row.LastSeenLocation);
        return new PublicCaseModel(
            row.PublicId, row.PetName, row.Species, row.Description, row.LastSeenAtUtc, row.AreaName,
            new GeoPointModel(lat, lon), PublicRadiusMeters, row.Status, row.ClosedAtUtc, row.HasPhoto);
    }

    /// <summary>
    /// Herkese açık medya: yalnızca publicId ile bulunan vakanın ilan fotoğrafı döner.
    /// Sorgu MediaAsset.CaseId üzerinden kurulduğu için ihbar fotoğrafları bu yoldan erişilemez.
    /// </summary>
    public async Task<MediaContent> GetPublicPhotoAsync(string publicId, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw PublicCaseNotFound();

        var media = await db.MediaAssets.AsNoTracking()
            .Where(m => m.CaseId != null && db.Cases.Any(c => c.Id == m.CaseId && c.PublicId == publicId))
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
            db.MediaAssets.Any(m => m.CaseId == c.Id),
            db.Sightings.Count(s => s.CaseId == c.Id),
            db.Sightings.Count(s => s.CaseId == c.Id && s.Status == SightingStatus.Pending)));

    internal static NotFoundException CaseNotFound() => new("Vaka bulunamadı.");
    internal static NotFoundException PublicCaseNotFound() => new("İlan bulunamadı.");
}
