using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PatiIz.Api.Contracts;
using PatiIz.Api.Http;
using PatiIz.Application.Cases;
using PatiIz.Application.Moderation;
using PatiIz.Domain.Cases;

namespace PatiIz.Api.Controllers;

/// <summary>Yönetim portalının kimlik uçları (ayrı Keycloak istemcisi ve çerez).</summary>
[ApiController]
[Route("api/admin/auth")]
public sealed class AdminAuthController(
    IAntiforgery antiforgery,
    IOptions<AdminPortalOptions> portal,
    IOptionsMonitor<OpenIdConnectOptions> oidcOptions) : ControllerBase
{
    [HttpGet("login")]
    public IActionResult Login(string? returnUrl) =>
        Challenge(new AuthenticationProperties { RedirectUri = SafePortalPath(returnUrl) }, AdminAuthSetup.OidcScheme);

    [HttpGet("me")]
    [Authorize(Policy = AdminAuthSetup.ModeratorPolicy)]
    public ActionResult<CurrentUserResponse> Me() => new CurrentUserResponse(User.GetSubject(), User.GetEmail());

    /// <summary>Antiforgery token'ı moderatör kimliğine bağlıdır; bu yüzden yalnız oturum açmış moderatöre verilir.</summary>
    [HttpGet("csrf")]
    [Authorize(Policy = AdminAuthSetup.ModeratorPolicy)]
    public ActionResult<CsrfTokenResponse> Csrf()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new CsrfTokenResponse(tokens.RequestToken!, tokens.HeaderName!);
    }

    [HttpPost("logout")]
    [Authorize(Policy = AdminAuthSetup.ModeratorPolicy)]
    public async Task<ActionResult<LogoutResponse>> Logout(CancellationToken ct)
    {
        var current = await HttpContext.AuthenticateAsync(AdminAuthSetup.CookieScheme);
        var idToken = current.Properties?.GetTokenValue("id_token");
        await HttpContext.SignOutAsync(AdminAuthSetup.CookieScheme);

        var home = portal.Value.Link("/");
        var options = oidcOptions.Get(AdminAuthSetup.OidcScheme);
        string? endSession = null;
        try
        {
            endSession = (await options.ConfigurationManager!.GetConfigurationAsync(ct)).EndSessionEndpoint;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Keycloak'a ulaşılamıyor: yerel oturum yine de kapandı.
        }
        if (string.IsNullOrEmpty(endSession)) return new LogoutResponse(home);

        var query = new Dictionary<string, string?>
        {
            ["client_id"] = options.ClientId,
            ["post_logout_redirect_uri"] = home,
            ["id_token_hint"] = idToken,
        };
        return new LogoutResponse(Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(endSession,
            query.Where(p => p.Value is not null)!));
    }

    private static string SafePortalPath(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal) && !returnUrl.Contains('\r') && !returnUrl.Contains('\n')
            ? returnUrl
            : "/";
}

/// <summary>Moderasyon uçları: yalnız <c>moderator</c> rolüyle açılmış yönetim portalı oturumu.</summary>
[ApiController]
[Authorize(Policy = AdminAuthSetup.ModeratorPolicy)]
[Route("api/admin")]
public sealed class AdminController(ModerationService moderation, CaseService cases) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<ModerationDashboard> Dashboard(CancellationToken ct) => moderation.DashboardAsync(ct);

    [HttpGet("reports")]
    public Task<IReadOnlyList<ModerationReportItem>> Reports([FromQuery] bool pendingOnly = true, CancellationToken ct = default) =>
        moderation.ListReportsAsync(pendingOnly, ct);

    [HttpPost("reports/{reportId:guid}/dismiss")]
    public async Task<IActionResult> DismissReport(Guid reportId, CancellationToken ct)
    {
        await moderation.DismissReportAsync(reportId, User.GetSubject(), ct);
        return NoContent();
    }

    [HttpGet("cases")]
    public async Task<ActionResult<ModerationCasePageResponse>> Cases(
        [FromQuery] string? q, [FromQuery] CaseStatus? status, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        if (q is { Length: > ModerationService.QueryMaxLength })
            ModelState.AddModelError("q", $"Arama en fazla {ModerationService.QueryMaxLength} karakter olabilir.");
        if (page < 1) ModelState.AddModelError("page", "Sayfa 1 veya daha büyük olmalı.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var result = await moderation.ListCasesAsync(q, status, page, ct);
        return new ModerationCasePageResponse(result.Items.Select(r => r.ToResponse()).ToList(), result.Total, result.Page, result.PageSize);
    }

    [HttpGet("cases/{id:guid}")]
    public async Task<ModerationCaseDetailResponse> Case(Guid id, CancellationToken ct) =>
        (await moderation.GetCaseAsync(id, ct)).ToResponse();

    [HttpPost("cases/{id:guid}/remove")]
    public async Task<ModerationCaseDetailResponse> Remove(Guid id, RemoveCaseRequest request, CancellationToken ct) =>
        (await moderation.RemoveCaseAsync(id, request.Reason, User.GetSubject(), ct)).ToResponse();

    [HttpPost("cases/{id:guid}/restore")]
    public async Task<ModerationCaseDetailResponse> Restore(Guid id, CancellationToken ct) =>
        (await moderation.RestoreCaseAsync(id, User.GetSubject(), ct)).ToResponse();

    [HttpGet("cases/{id:guid}/photo")]
    public async Task<IActionResult> Photo(Guid id, CancellationToken ct)
    {
        var media = await cases.GetCasePhotoForModeratorAsync(id, ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(media.Content, media.ContentType);
    }
}
