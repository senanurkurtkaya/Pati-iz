using Microsoft.EntityFrameworkCore;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Cases;
using PatiIz.Application.Common;
using PatiIz.Application.Media;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Common;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Media;
using PatiIz.Domain.Sightings;

namespace PatiIz.Application.Sightings;

/// <param name="ReporterContact">İsteğe bağlı telefon/e-posta; yalnız <paramref name="ContactConsent"/> ile kabul edilir.</param>
public sealed record SubmitSightingCommand(
    DateTime SeenAtUtc, double Latitude, double Longitude, string? Note,
    string? ReporterContact = null, bool ContactConsent = false);

public sealed record SubmittedSightingModel(Guid Id, DateTime CreatedAtUtc);

public sealed class SightingService(
    IAppDbContext db,
    IImageProcessor imageProcessor,
    IMediaStorage storage,
    MediaUploadCoordinator uploads,
    TimeProvider clock)
{
    /// <summary>
    /// Anonim ihbar. Vakanın açık olduğu burada erken kontrol edilir; kapatma ile eşzamanlı
    /// gelen isteklere karşı asıl güvence, sightings tablosundaki tetikleyicinin vaka satırını
    /// FOR SHARE ile kilitleyip durumu yeniden kontrol etmesidir (bkz. Infrastructure migration).
    /// </summary>
    public async Task<SubmittedSightingModel> SubmitAsync(
        string publicId, SubmitSightingCommand command, ImageUpload? photo, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw CaseService.PublicCaseNotFound();

        var searchCase = await db.Cases.AsNoTracking().SingleOrDefaultAsync(c => c.PublicId == publicId, ct)
            ?? throw CaseService.PublicCaseNotFound();

        var now = clock.GetUtcNow().UtcDateTime;
        var sighting = Sighting.Submit(
            Guid.CreateVersion7(), searchCase, command.SeenAtUtc,
            GeoLocation.Create(command.Latitude, command.Longitude), command.Note, now,
            command.ReporterContact, command.ContactConsent);
        db.Sightings.Add(sighting);
        // Bildirim ihbarla aynı commit'te kuyruğa girer: ihbar kaydedildiyse bildirim kaybolmaz.
        db.OutboxMessages.Add(OutboxMessage.Create(new SightingSubmitted(searchCase.Id, sighting.Id), now));

        if (photo is null)
        {
            await db.SaveChangesAsync(ct);
        }
        else
        {
            var image = await imageProcessor.ProcessAsync(photo, ct);
            var media = MediaAsset.ForSighting(
                Guid.CreateVersion7(), sighting.Id, image.ContentType, image.Bytes.Length, image.Width, image.Height, now);
            db.MediaAssets.Add(media);
            await uploads.StoreThenPersistAsync(media.StorageKey, image, token => db.SaveChangesAsync(token), ct);
        }

        return new SubmittedSightingModel(sighting.Id, sighting.CreatedAtUtc);
    }

    public async Task<IReadOnlyList<SightingModel>> ListForOwnerAsync(Guid caseId, string ownerSub, CancellationToken ct)
    {
        await EnsureOwnsCaseAsync(caseId, ownerSub, ct);

        return await db.Sightings.AsNoTracking()
            .Where(s => s.CaseId == caseId)
            .OrderByDescending(s => s.SeenAtUtc)
            .Select(s => new SightingModel(
                s.Id, s.SeenAtUtc, GeoPointModel.FromNullable(s.Location), s.Note, s.Status, s.CreatedAtUtc,
                db.MediaAssets.Any(m => m.SightingId == s.Id), s.ReporterContact, s.LocationErasedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<SightingModel> ReviewAsync(
        Guid caseId, Guid sightingId, string ownerSub, SightingStatus status, CancellationToken ct)
    {
        var sighting = await db.Sightings
            .Where(s => s.Id == sightingId && s.CaseId == caseId
                        && db.Cases.Any(c => c.Id == caseId && c.OwnerSub == ownerSub))
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException("İhbar bulunamadı.");

        sighting.Review(status);
        await db.SaveChangesAsync(ct);

        var hasPhoto = await db.MediaAssets.AnyAsync(m => m.SightingId == sighting.Id, ct);
        return new SightingModel(
            sighting.Id, sighting.SeenAtUtc, GeoPointModel.FromNullable(sighting.Location),
            sighting.Note, sighting.Status, sighting.CreatedAtUtc, hasPhoto,
            sighting.ReporterContact, sighting.LocationErasedAtUtc);
    }

    /// <summary>İhbar fotoğrafı yalnızca vakanın sahibine döner; sahiplik sorgunun içinde doğrulanır.</summary>
    public async Task<MediaContent> GetPhotoForOwnerAsync(Guid caseId, Guid sightingId, string ownerSub, CancellationToken ct)
    {
        var media = await db.MediaAssets.AsNoTracking()
            .Where(m => m.SightingId == sightingId
                        && db.Sightings.Any(s => s.Id == sightingId && s.CaseId == caseId
                                                 && db.Cases.Any(c => c.Id == caseId && c.OwnerSub == ownerSub)))
            .Select(m => new { m.StorageKey, m.ContentType })
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Fotoğraf bulunamadı.");

        return await CaseService.OpenStoredAsync(storage, media.StorageKey, media.ContentType, ct);
    }

    private async Task EnsureOwnsCaseAsync(Guid caseId, string ownerSub, CancellationToken ct)
    {
        if (!await db.Cases.AnyAsync(c => c.Id == caseId && c.OwnerSub == ownerSub, ct))
            throw CaseService.CaseNotFound();
    }
}
