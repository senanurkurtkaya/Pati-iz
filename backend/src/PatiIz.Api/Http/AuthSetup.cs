using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using PatiIz.Application.Accounts;
using PatiIz.Application.Notifications;

namespace PatiIz.Api.Http;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Keycloak realm adresi; token'lardaki issuer (tarayıcının gördüğü adres).</summary>
    [Required] public string Authority { get; set; } = "";

    /// <summary>
    /// İsteğe bağlı: discovery belgesinin sunucu içi adresi (Compose'da http://keycloak:8080/...).
    /// Boşsa Authority kullanılır.
    /// </summary>
    public string? MetadataAddress { get; set; }

    [Required] public string ClientId { get; set; } = "";
    [Required] public string ClientSecret { get; set; } = "";
    public bool RequireHttpsMetadata { get; set; } = true;
    public bool SecureCookies { get; set; } = true;

    /// <summary>Hesap silme gibi hassas işlemlerden önce yeniden giriş yapılmış olması gereken süre.</summary>
    public int ReauthenticationMinutes { get; set; } = 5;
}

/// <summary>
/// BFF kimlik doğrulama: API, Keycloak'ın gizli OIDC istemcisidir (authorization code + PKCE). Başarılı girişte
/// tarayıcıya yalnız <c>patiiz.auth</c> çerezi verilir; çerez veritabanındaki oturumun kimliğini taşır.
/// ID/access token'ları sunucuda, şifreli oturum kaydında durur ve tarayıcıya hiç ulaşmaz.
/// </summary>
public static class AuthSetup
{
    public const string CookieScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    public const string OidcScheme = OpenIdConnectDefaults.AuthenticationScheme;
    public const string CallbackPath = "/api/auth/signin-oidc";

    /// <summary>AuthenticationProperties.Items anahtarları (challenge → yönlendirme).</summary>
    public const string FlowItem = "patiiz.flow";

    public static IServiceCollection AddPatiIzAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        var securePolicy = auth.SecureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

        services.AddSingleton<DbTicketStore>();
        services.AddOptions<CookieAuthenticationOptions>(CookieScheme)
            .Configure<DbTicketStore>((o, store) => o.SessionStore = store);

        services.AddAuthentication(o =>
            {
                o.DefaultScheme = CookieScheme;
                // API uçları kimlik sağlayıcıya yönlendirmez; 401 döner. Giriş yalnız /api/auth/login ile başlar.
                o.DefaultChallengeScheme = CookieScheme;
            })
            .AddCookie(CookieScheme, o =>
            {
                o.Cookie.Name = "patiiz.auth";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = securePolicy;
                o.ExpireTimeSpan = TimeSpan.FromDays(14);
                o.SlidingExpiration = true;
                o.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; },
                    OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; },
                };
            })
            .AddOpenIdConnect(OidcScheme, o =>
            {
                o.SignInScheme = CookieScheme;
                o.Authority = auth.Authority;
                if (!string.IsNullOrWhiteSpace(auth.MetadataAddress)) o.MetadataAddress = auth.MetadataAddress;
                o.RequireHttpsMetadata = auth.RequireHttpsMetadata;
                o.ClientId = auth.ClientId;
                o.ClientSecret = auth.ClientSecret;
                o.ResponseType = OpenIdConnectResponseType.Code;
                o.ResponseMode = OpenIdConnectResponseMode.Query; // SameSite=Lax çerezlerle uyumlu üst düzey GET
                o.UsePkce = true;
                // PAR (RFC 9126): yetkilendirme parametreleri (PKCE, prompt, redirect_uri) tarayıcı adresinde değil,
                // istemci kimliğiyle doğrulanmış backchannel isteğinde gider; adreste yalnızca tek kullanımlık request_uri olur.
                o.PushedAuthorizationBehavior = PushedAuthorizationBehavior.Require;
                o.Scope.Clear();
                o.Scope.Add("openid");
                o.Scope.Add("email");
                o.CallbackPath = CallbackPath;
                o.MapInboundClaims = false;
                o.GetClaimsFromUserInfoEndpoint = false;
                // id_token yalnız Keycloak oturumunu kapatırken (id_token_hint) kullanılır; oturum kaydında şifreli durur.
                o.SaveTokens = true;
                o.DisableTelemetry = true;
                o.CorrelationCookie.Name = "patiiz.oidc.c.";
                o.NonceCookie.Name = "patiiz.oidc.n.";
                foreach (var cookie in new[] { o.CorrelationCookie, o.NonceCookie })
                {
                    cookie.SameSite = SameSiteMode.Lax;
                    cookie.SecurePolicy = securePolicy;
                }
                o.Events = new OpenIdConnectEvents
                {
                    OnRedirectToIdentityProvider = RedirectToIdentityProvider,
                    OnTokenValidated = TokenValidated,
                    OnRemoteFailure = RemoteFailure,
                };
            });
        return services;
    }

    private static Task RedirectToIdentityProvider(RedirectContext ctx)
    {
        var links = ctx.HttpContext.RequestServices.GetRequiredService<IOptions<AppLinkOptions>>().Value;
        // API frontend proxy'sinin arkasında: tarayıcının döneceği adres her zaman uygulamanın public adresidir.
        ctx.ProtocolMessage.RedirectUri = links.Link(CallbackPath);

        if (ctx.Properties.Items.TryGetValue(FlowItem, out var flow) && flow == "register"
            && ctx.ProtocolMessage.IssuerAddress.EndsWith("/auth", StringComparison.Ordinal))
        {
            // Keycloak'ın kayıt sayfası, authorize ile aynı parametreleri alan /registrations ucudur.
            ctx.ProtocolMessage.IssuerAddress = ctx.ProtocolMessage.IssuerAddress[..^"/auth".Length] + "/registrations";
        }

        ctx.ProtocolMessage.SetParameter("ui_locales", "tr");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Oturuma yalnız gereken dört talep konur. E-postası doğrulanmamış hesap kabul edilmez
    /// (Keycloak verifyEmail açık olduğu için normalde buraya ulaşmaz).
    /// </summary>
    private static async Task TokenValidated(TokenValidatedContext ctx)
    {
        var source = ctx.Principal!;
        var subject = source.FindFirstValue(PatiIzClaims.Subject);
        var email = source.FindFirstValue(PatiIzClaims.Email);
        var verified = string.Equals(source.FindFirstValue(PatiIzClaims.EmailVerified), "true", StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email) || !verified)
        {
            ctx.Fail("Hesabın doğrulanmış bir e-postası yok.");
            return;
        }

        var claims = new List<Claim>
        {
            new(PatiIzClaims.Subject, subject),
            new(PatiIzClaims.Email, email),
            new(PatiIzClaims.EmailVerified, "true"),
        };
        if (source.FindFirstValue(PatiIzClaims.AuthTime) is { } authTime)
            claims.Add(new Claim(PatiIzClaims.AuthTime, authTime));
        ctx.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, OidcScheme, PatiIzClaims.Email, "role"));

        var profiles = ctx.HttpContext.RequestServices.GetRequiredService<OwnerProfileService>();
        await profiles.RecordSignInAsync(subject, email, emailVerified: true, ctx.HttpContext.RequestAborted);
    }

    /// <summary>İptal edilen giriş, süresi dolan state vb.: kullanıcı hata ayrıntısı görmeden giriş sayfasına döner.</summary>
    private static Task RemoteFailure(RemoteFailureContext ctx)
    {
        var links = ctx.HttpContext.RequestServices.GetRequiredService<IOptions<AppLinkOptions>>().Value;
        var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("PatiIz.Auth");
        logger.LogWarning(ctx.Failure, "OIDC sign-in failed");
        ctx.Response.Redirect(links.Link("/giris?hata=1"));
        ctx.HandleResponse();
        return Task.CompletedTask;
    }

    /// <summary>Yalnız uygulama içi göreli yollar (açık yönlendirme yok).</summary>
    public static string SafeReturnPath(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal) && !returnUrl.Contains('\r') && !returnUrl.Contains('\n')
            ? returnUrl
            : "/panel/vakalar";
}
