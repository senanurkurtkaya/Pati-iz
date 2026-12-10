using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatiIz.Api.Contracts;
using PatiIz.Api.Http;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Cases;
using PatiIz.Application.Sightings;

namespace PatiIz.Api.Controllers;

/// <summary>Sahip paneli. Her işlemde vaka sahipliği Application katmanında sorgunun içinde doğrulanır.</summary>
[ApiController]
[Authorize]
[Route("api/cases")]
public sealed class CasesController(CaseService cases, SightingService sightings) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadLimits.MultipartRequestBytes)]
    [MultipartUploadLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimits.MultipartRequestBytes)]
    public async Task<ActionResult<OwnerCaseResponse>> Create([FromForm] CreateCaseForm form, CancellationToken ct)
    {
        var command = new OpenCaseCommand(
            form.PetName, form.Species!.Value, form.Description, form.LastSeenAt!.Value.UtcDateTime,
            form.Latitude!.Value, form.Longitude!.Value, form.AreaName,
            form.ListedPublicly ?? true, form.ContactPhone, form.ContactEmail, form.ContactConsent);

        await using var photo = form.Photo?.OpenReadStream();
        var upload = form.Photo is null ? null : new ImageUpload(photo!, form.Photo.Length, form.Photo.ContentType);

        var created = await cases.OpenAsync(User.GetSubject(), command, upload, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created.ToResponse());
    }

    [HttpGet("mine")]
    public async Task<IEnumerable<OwnerCaseResponse>> Mine(CancellationToken ct) =>
        (await cases.ListMineAsync(User.GetSubject(), ct)).Select(c => c.ToResponse());

    [HttpGet("{id:guid}")]
    public async Task<OwnerCaseResponse> Get(Guid id, CancellationToken ct) =>
        (await cases.GetForOwnerAsync(id, User.GetSubject(), ct)).ToResponse();

    /// <summary>Açık vakanın metin ve konum güncellemesi; istemcinin gördüğü sürüm güncel değilse 409.</summary>
    [HttpPatch("{id:guid}")]
    public async Task<OwnerCaseResponse> Update(Guid id, UpdateCaseRequest request, CancellationToken ct)
    {
        var command = new UpdateCaseCommand(
            request.PetName, request.Description, request.LastSeenAt!.Value.UtcDateTime,
            request.Latitude!.Value, request.Longitude!.Value, request.AreaName, request.Version!.Value);
        return (await cases.UpdateAsync(id, User.GetSubject(), command, ct)).ToResponse();
    }

    /// <summary>İlan fotoğrafını değiştirir (yoksa ekler). Eski nesne commit'ten sonra worker tarafından silinir.</summary>
    [HttpPut("{id:guid}/photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadLimits.MultipartRequestBytes)]
    [MultipartUploadLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimits.MultipartRequestBytes)]
    public async Task<OwnerCaseResponse> ReplacePhoto(Guid id, [FromForm] ReplacePhotoForm form, CancellationToken ct)
    {
        await using var photo = form.Photo!.OpenReadStream();
        var upload = new ImageUpload(photo, form.Photo.Length, form.Photo.ContentType);
        return (await cases.ReplacePhotoAsync(id, User.GetSubject(), upload, ct)).ToResponse();
    }

    [HttpPatch("{id:guid}/notifications")]
    public async Task<OwnerCaseResponse> SetNotifications(Guid id, SetNotificationsRequest request, CancellationToken ct) =>
        (await cases.SetSightingNotificationsAsync(id, User.GetSubject(), request.Enabled!.Value, ct)).ToResponse();

    /// <summary>İlanı herkese açık listede göster/gizle (bağlantıyla erişim değişmez).</summary>
    [HttpPatch("{id:guid}/listing")]
    public async Task<OwnerCaseResponse> SetListing(Guid id, SetListingRequest request, CancellationToken ct) =>
        (await cases.SetPublicListingAsync(id, User.GetSubject(), request.ListedPublicly!.Value, ct)).ToResponse();

    /// <summary>Herkese açık iletişim bilgisi (açık rızayla); boş gönderilirse silinir.</summary>
    [HttpPut("{id:guid}/contact")]
    public async Task<OwnerCaseResponse> SetContact(Guid id, SetContactRequest request, CancellationToken ct) =>
        (await cases.SetContactAsync(id, User.GetSubject(), request.Phone, request.Email, request.Consent, ct)).ToResponse();

    /// <summary>"Hâlâ arıyorum": süreyi yeniler; arşivlenmiş ilanı yeniden açar.</summary>
    [HttpPost("{id:guid}/confirm")]
    public async Task<OwnerCaseResponse> ConfirmStillSearching(Guid id, CancellationToken ct) =>
        (await cases.ConfirmStillSearchingAsync(id, User.GetSubject(), ct)).ToResponse();

    [HttpPatch("{id:guid}/status")]
    public async Task<OwnerCaseResponse> ChangeStatus(Guid id, ChangeCaseStatusRequest request, CancellationToken ct) =>
        (await cases.ChangeStatusAsync(id, User.GetSubject(), request.Status!.Value, ct)).ToResponse();

    [HttpGet("{id:guid}/sightings")]
    public async Task<IEnumerable<SightingResponse>> Sightings(Guid id, CancellationToken ct) =>
        (await sightings.ListForOwnerAsync(id, User.GetSubject(), ct)).Select(s => s.ToResponse(id));

    [HttpPatch("{id:guid}/sightings/{sightingId:guid}/status")]
    public async Task<SightingResponse> ChangeSightingStatus(
        Guid id, Guid sightingId, ChangeSightingStatusRequest request, CancellationToken ct) =>
        (await sightings.ReviewAsync(id, sightingId, User.GetSubject(), request.Status!.Value, ct)).ToResponse(id);

    /// <summary>İhbar fotoğrafı: yalnızca vaka sahibine, önbelleğe alınmadan sunulur.</summary>
    [HttpGet("{id:guid}/sightings/{sightingId:guid}/photo")]
    public async Task<IActionResult> SightingPhoto(Guid id, Guid sightingId, CancellationToken ct)
    {
        var media = await sightings.GetPhotoForOwnerAsync(id, sightingId, User.GetSubject(), ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(media.Content, media.ContentType);
    }
}
