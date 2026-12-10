using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PatiIz.Api.Contracts;
using PatiIz.Api.Http;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Cases;
using PatiIz.Application.Moderation;
using PatiIz.Application.Sightings;

namespace PatiIz.Api.Controllers;

/// <summary>Paylaşım bağlantısıyla erişilen, hesap gerektirmeyen uçlar.</summary>
[ApiController]
[Route("api/public/cases/{publicId}")]
public sealed class PublicCasesController(
    CaseService cases, SightingService sightings, ModerationService moderation) : ControllerBase
{
    [HttpGet]
    public async Task<PublicCaseResponse> Get(string publicId, CancellationToken ct) =>
        (await cases.GetPublicAsync(publicId, ct)).ToResponse();

    /// <summary>Yalnızca ilan fotoğrafı. İhbar fotoğrafları bu uçtan hiçbir koşulda dönmez.</summary>
    [HttpGet("photo")]
    public async Task<IActionResult> Photo(string publicId, CancellationToken ct)
    {
        var media = await cases.GetPublicPhotoAsync(publicId, ct);
        Response.Headers.CacheControl = "public, max-age=300";
        return File(media.Content, media.ContentType);
    }

    /// <summary>Sahibin rızayla paylaştığı iletişim bilgisi; sayfaya gömülmez, "Göster" ile IP başına sınırlı alınır.</summary>
    [HttpGet("contact")]
    [EnableRateLimiting(RateLimitPolicies.Contact)]
    public async Task<PublicContactResponse> Contact(string publicId, CancellationToken ct)
    {
        var contact = await cases.GetPublicContactAsync(publicId, ct);
        Response.Headers.CacheControl = "private, no-store";
        return new PublicContactResponse(contact.Phone, contact.Email);
    }

    /// <summary>Görüntülenme sayacını artırır. İstemci aynı tarayıcıda günde bir kez çağırır.</summary>
    [HttpPost("views")]
    [EnableRateLimiting(RateLimitPolicies.Views)]
    public async Task<IActionResult> RecordView(string publicId, CancellationToken ct)
    {
        await cases.RecordViewAsync(publicId, ct);
        return NoContent();
    }

    /// <summary>Ziyaretçinin ilanı moderatöre bildirmesi (hesap gerekmez; bildirenin kimliği/IP'si saklanmaz).</summary>
    [HttpPost("reports")]
    [EnableRateLimiting(RateLimitPolicies.Reports)]
    public async Task<IActionResult> Report(string publicId, SubmitReportRequest request, CancellationToken ct)
    {
        await moderation.SubmitReportAsync(publicId, request.Reason!.Value, request.Note, ct);
        return StatusCode(StatusCodes.Status202Accepted);
    }

    /// <summary>
    /// Anonim ihbar (+ isteğe bağlı fotoğraf, aynı istekte). IP bazlı rate limit ve istek boyutu sınırı uygulanır.
    /// Kapalı vakada 409 döner.
    /// </summary>
    [HttpPost("sightings")]
    [EnableRateLimiting(RateLimitPolicies.Sightings)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadLimits.MultipartRequestBytes)]
    [MultipartUploadLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimits.MultipartRequestBytes)]
    public async Task<ActionResult<SubmitSightingResponse>> Submit(
        string publicId, [FromForm] SubmitSightingForm form, CancellationToken ct)
    {
        var command = new SubmitSightingCommand(
            form.SeenAt!.Value.UtcDateTime, form.Latitude!.Value, form.Longitude!.Value, form.Note,
            form.Contact, form.ContactConsent);

        await using var photo = form.Photo?.OpenReadStream();
        var upload = form.Photo is null ? null : new ImageUpload(photo!, form.Photo.Length, form.Photo.ContentType);

        var result = await sightings.SubmitAsync(publicId, command, upload, ct);
        return StatusCode(StatusCodes.Status201Created, new SubmitSightingResponse(result.Id, result.CreatedAtUtc));
    }
}
