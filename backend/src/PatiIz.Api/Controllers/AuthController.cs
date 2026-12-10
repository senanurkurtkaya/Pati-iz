using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PatiIz.Api.Contracts;
using PatiIz.Api.Http;
using PatiIz.Application.Accounts;
using PatiIz.Application.Notifications;

namespace PatiIz.Api.Controllers;

/// <summary>
/// BFF kimlik uçları. Giriş, kayıt, şifre sıfırlama, e-posta doğrulama ve kaba kuvvet koruması
/// Keycloak'tadır; API yalnız OIDC akışını başlatır, oturum çerezini verir ve kapatır.
/// </summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IAntiforgery antiforgery,
    AccountDeletionService accountDeletion,
    IOptions<AuthOptions> authOptions,
    IOptions<AppLinkOptions> links,
    IOptionsMonitor<OpenIdConnectOptions> oidcOptions,
    TimeProvider clock) : ControllerBase
{
    /// <summary>
    /// Antiforgery çerezini yazar ve isteğe eklenecek token'ı döner.
    /// Token kimliğe bağlı olduğundan giriş/çıkıştan sonra yeniden alınmalıdır.
    /// </summary>
    [HttpGet("csrf")]
    public ActionResult<CsrfTokenResponse> Csrf()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new CsrfTokenResponse(tokens.RequestToken!, tokens.HeaderName!);
    }

    /// <summary>
    /// Keycloak giriş sayfasına yönlendirir (tam sayfa gezinme). <paramref name="reauth"/> hassas işlemlerden
    /// önce şifrenin yeniden sorulmasını zorlar.
    /// </summary>
    [HttpGet("login")]
    public IActionResult Login(string? returnUrl, bool reauth = false) =>
        Challenge(Properties(returnUrl, flow: "login", reauth), AuthSetup.OidcScheme);

    /// <summary>Keycloak kayıt sayfasına yönlendirir; e-posta doğrulandıktan sonra uygulamaya döner.</summary>
    [HttpGet("register")]
    public IActionResult Register(string? returnUrl) =>
        Challenge(Properties(returnUrl, flow: "register", reauth: false), AuthSetup.OidcScheme);

    /// <summary>
    /// Uygulama oturumunu kapatır ve tarayıcının açacağı Keycloak çıkış adresini döner (SSO oturumu da kapanır).
    /// </summary>
    [HttpPost("logout")]
    public async Task<ActionResult<LogoutResponse>> Logout(CancellationToken ct)
    {
        var current = await HttpContext.AuthenticateAsync(AuthSetup.CookieScheme);
        var idToken = current.Properties?.GetTokenValue("id_token");
        await HttpContext.SignOutAsync(AuthSetup.CookieScheme);

        var home = links.Value.Link("/");
        var options = oidcOptions.Get(AuthSetup.OidcScheme);
        string? endSession = null;
        try
        {
            endSession = (await options.ConfigurationManager!.GetConfigurationAsync(ct)).EndSessionEndpoint;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Keycloak'a ulaşılamıyor: yerel oturum yine de kapandı.
        }
        if (string.IsNullOrEmpty(endSession) || !current.Succeeded) return new LogoutResponse(home);

        var query = new Dictionary<string, string?>
        {
            ["client_id"] = options.ClientId,
            ["post_logout_redirect_uri"] = home,
            ["id_token_hint"] = idToken,
        };
        return new LogoutResponse(Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(endSession,
            query.Where(p => p.Value is not null)!));
    }

    [HttpGet("me")]
    [Authorize]
    public ActionResult<CurrentUserResponse> Me() => new CurrentUserResponse(User.GetSubject(), User.GetEmail());

    /// <summary>
    /// KVKK: hesabı ve hesaba bağlı tüm vakaları, ihbarları, fotoğrafları ve oturumları siler; hesabı Keycloak'tan
    /// kaldırır. Son birkaç dakika içinde yeniden giriş yapılmış olmalıdır (<c>/api/auth/login?reauth=true</c>).
    /// </summary>
    [HttpPost("account/delete")]
    [Authorize]
    public async Task<IActionResult> DeleteAccount(CancellationToken ct)
    {
        var authTime = User.GetAuthTime();
        var window = TimeSpan.FromMinutes(authOptions.Value.ReauthenticationMinutes);
        if (authTime is null || clock.GetUtcNow() - authTime.Value > window)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Yeniden giriş gerekli",
                detail: "Güvenliğiniz için hesabınızı silmeden önce şifrenizle yeniden giriş yapın.",
                extensions: new Dictionary<string, object?> { ["code"] = "reauthentication_required" });
        }

        await accountDeletion.DeleteAsync(User.GetSubject(), ct);
        await HttpContext.SignOutAsync(AuthSetup.CookieScheme);
        return NoContent();
    }

    private static AuthenticationProperties Properties(string? returnUrl, string flow, bool reauth)
    {
        var properties = new OpenIdConnectChallengeProperties { RedirectUri = AuthSetup.SafeReturnPath(returnUrl) };
        properties.Items[AuthSetup.FlowItem] = flow;
        if (reauth)
        {
            properties.Prompt = "login";
            properties.MaxAge = TimeSpan.Zero;
        }
        return properties;
    }
}
