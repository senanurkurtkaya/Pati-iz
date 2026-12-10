using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PatiIz.Api.Contracts;
using PatiIz.Api.Http;
using PatiIz.Application.Cases;
using PatiIz.Domain.Cases;

namespace PatiIz.Api.Controllers;

/// <summary>Herkese açık kayıp ilanları listesi (kartlar). Konum içermez; sahibin listeden çıkardığı ilanlar yoktur.</summary>
[ApiController]
[Route("api/public/cases")]
public sealed class PublicCaseListController(PublicCaseDirectory directory) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    public async Task<ActionResult<PublicCaseListResponse>> List(
        [FromQuery] Species? species, [FromQuery] string? area, [FromQuery] string? cursor, [FromQuery] int? pageSize, CancellationToken ct)
    {
        if (cursor is not null && !PublicCaseDirectory.IsValidCursor(cursor))
            ModelState.AddModelError("cursor", "Geçersiz sayfa imleci.");
        if (pageSize is < 1 or > PublicCaseDirectory.MaxPageSize)
            ModelState.AddModelError("pageSize", $"Sayfa boyutu 1 ile {PublicCaseDirectory.MaxPageSize} arasında olmalı.");
        if (!string.IsNullOrWhiteSpace(area) && !PublicCaseDirectory.IsValidAreaQuery(area))
            ModelState.AddModelError("area",
                $"Semt araması {PublicCaseDirectory.AreaQueryMinLength} ile {PublicCaseDirectory.AreaQueryMaxLength} karakter arasında olmalı.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        Response.Headers.CacheControl = "public, max-age=30";
        var page = await directory.ListAsync(species, area, cursor, pageSize, ct);
        return new PublicCaseListResponse(page.Items.Select(c => c.ToResponse()).ToList(), page.NextCursor);
    }
}
