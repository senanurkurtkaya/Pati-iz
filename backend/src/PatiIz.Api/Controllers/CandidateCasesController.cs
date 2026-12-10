using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PatiIz.Api.Contracts;
using PatiIz.Api.Http;
using PatiIz.Application.Matching;

namespace PatiIz.Api.Controllers;

/// <summary>
/// Hesap gerektirmeyen "bir hayvan gördüm" araması: yakındaki açık kayıp ilanları, mesafe ve zaman yakınlığına göre.
/// </summary>
[ApiController]
[Route("api/public/candidate-cases")]
public sealed class CandidateCasesController(CandidateCaseService candidates, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.Search)]
    public async Task<ActionResult<IEnumerable<CandidateCaseResponse>>> Search(
        [FromQuery] CandidateSearchQuery query, CancellationToken ct)
    {
        if (query.SeenAt!.Value > clock.GetUtcNow().AddMinutes(5))
        {
            ModelState.AddModelError("seenAt", "Görülme zamanı gelecekte olamaz.");
            return ValidationProblem(ModelState);
        }

        var radiusMeters = (query.RadiusKm ?? CandidateCaseService.DefaultRadiusMeters / 1000) * 1000;
        var results = await candidates.FindAsync(new CandidateSearch(
            query.Latitude!.Value, query.Longitude!.Value, query.SeenAt.Value.UtcDateTime, query.Species, radiusMeters), ct);
        return Ok(results.Select(c => c.ToResponse()));
    }
}
