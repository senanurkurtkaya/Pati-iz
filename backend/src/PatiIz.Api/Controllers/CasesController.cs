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
            form.Latitude!.Value, form.Longitude!.Value, form.AreaName);

        await using var photo = form.Photo?.OpenReadStream();
        var upload = form.Photo is null ? null : new ImageUpload(photo!, form.Photo.Length, form.Photo.ContentType);

        var created = await cases.OpenAsync(User.GetUserId(), command, upload, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created.ToResponse());
    }

    [HttpGet("mine")]
    public async Task<IEnumerable<OwnerCaseResponse>> Mine(CancellationToken ct) =>
        (await cases.ListMineAsync(User.GetUserId(), ct)).Select(c => c.ToResponse());

    [HttpGet("{id:guid}")]
    public async Task<OwnerCaseResponse> Get(Guid id, CancellationToken ct) =>
        (await cases.GetForOwnerAsync(id, User.GetUserId(), ct)).ToResponse();

    [HttpPatch("{id:guid}/status")]
    public async Task<OwnerCaseResponse> ChangeStatus(Guid id, ChangeCaseStatusRequest request, CancellationToken ct) =>
        (await cases.ChangeStatusAsync(id, User.GetUserId(), request.Status!.Value, ct)).ToResponse();

    [HttpGet("{id:guid}/sightings")]
    public async Task<IEnumerable<SightingResponse>> Sightings(Guid id, CancellationToken ct) =>
        (await sightings.ListForOwnerAsync(id, User.GetUserId(), ct)).Select(s => s.ToResponse(id));

    [HttpPatch("{id:guid}/sightings/{sightingId:guid}/status")]
    public async Task<SightingResponse> ChangeSightingStatus(
        Guid id, Guid sightingId, ChangeSightingStatusRequest request, CancellationToken ct) =>
        (await sightings.ReviewAsync(id, sightingId, User.GetUserId(), request.Status!.Value, ct)).ToResponse(id);

    /// <summary>İhbar fotoğrafı: yalnızca vaka sahibine, önbelleğe alınmadan sunulur.</summary>
    [HttpGet("{id:guid}/sightings/{sightingId:guid}/photo")]
    public async Task<IActionResult> SightingPhoto(Guid id, Guid sightingId, CancellationToken ct)
    {
        var media = await sightings.GetPhotoForOwnerAsync(id, sightingId, User.GetUserId(), ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(media.Content, media.ContentType);
    }
}
