using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace PatiIz.Api.Http;

public sealed class AdminPortalOptions
{
    public const string SectionName = "AdminPortal";

    /// <summary>Yönetim portalının tarayıcıdaki adresi (yerelde http://localhost:3001).</summary>
    [Required] public string PublicBaseUrl { get; set; } = "";
    [Required] public string ClientId { get; set; } = "";
    [Required] public string ClientSecret { get; set; } = "";

    /// <summary>Moderatör oturumunun en uzun süresi (kayan değil): rol geri alınırsa en geç bu süre sonra etkili olur.</summary>
    public int SessionHours { get; set; } = 8;

    public string Link(string path) => PublicBaseUrl.TrimEnd('/') + path;
}

/// <summary>
/// Yönetim portalı kimliği: ayrı Keycloak istemcisi (<c>pati-iz-admin-portal</c>), ayrı çerez (<c>patiiz.admin</c>) ve
/// yalnız <c>moderator</c> realm rolü taşıyan hesaplar. Kullanıcı oturumu (<c>patiiz.auth</c>) moderasyon uçlarında
/// geçmez; moderatör oturumu da kullanıcı uçlarında geçmez. Rol ID token'daki <c>roles</c> talebinden okunur.
/// </summary>
public static class AdminAuthSetup
{
    public const string CookieScheme = "Admin";
    public const string OidcScheme = "AdminOidc";
    public const string CallbackPath = "/api/admin/auth/signin-oidc";
    public const string ModeratorPolicy = "Moderator";
    public const string ModeratorRole = "moderator";
    public const string RoleClaim = "role";

    public static IServiceCollection AddPatiIzAdminAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AdminPortalOptions>()
            .Bind(configuration.GetSection(AdminPortalOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        var admin = configuration.GetSection(AdminPortalOptions.SectionName).Get<AdminPortalOptions>() ?? new AdminPortalOptions();
        var securePolicy = auth.SecureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

        services.AddOptions<CookieAuthenticationOptions>(CookieScheme)
            .Configure<DbTicketStore>((o, store) => o.SessionStore = store);

        services.AddAuthentication()
            .AddCookie(CookieScheme, o =>
            {
                o.Cookie.Name = "patiiz.admin";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Strict;
                o.Cookie.SecurePolicy = securePolicy;
                o.ExpireTimeSpan = TimeSpan.FromHours(Math.Max(1, admin.SessionHours));
                o.SlidingExpiration = false;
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
                o.ClientId = admin.ClientId;
                o.ClientSecret = admin.ClientSecret;
                o.ResponseType = OpenIdConnectResponseType.Code;
                o.ResponseMode = OpenIdConnectResponseMode.Query;
                o.UsePkce = true;
                o.PushedAuthorizationBehavior = PushedAuthorizationBehavior.Require;
                o.Scope.Clear();
                o.Scope.Add("openid");
                o.Scope.Add("email");
                o.CallbackPath = CallbackPath;
                o.MapInboundClaims = false;
                o.GetClaimsFromUserInfoEndpoint = false;
                o.SaveTokens = true;
                o.DisableTelemetry = true;
                o.CorrelationCookie.Name = "patiiz.admin.c.";
                o.NonceCookie.Name = "patiiz.admin.n.";
                foreach (var cookie in new[] { o.CorrelationCookie, o.NonceCookie })
                {
                    cookie.SameSite = SameSiteMode.Lax;
                    cookie.SecurePolicy = securePolicy;
                }
                o.Events = new OpenIdConnectEvents
                {
                    OnRedirectToIdentityProvider = ctx =>
                    {
                        var links = ctx.HttpContext.RequestServices.GetRequiredService<IOptions<AdminPortalOptions>>().Value;
                        ctx.ProtocolMessage.RedirectUri = links.Link(CallbackPath);
                        ctx.ProtocolMessage.SetParameter("ui_locales", "tr");
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = TokenValidated,
                    OnRemoteFailure = ctx =>
                    {
                        var links = ctx.HttpContext.RequestServices.GetRequiredService<IOptions<AdminPortalOptions>>().Value;
                        var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("PatiIz.AdminAuth");
                        logger.LogWarning(ctx.Failure, "Admin portal sign-in failed");
                        var forbidden = ctx.Failure?.Message == NotModeratorMessage;
                        ctx.Response.Redirect(links.Link(forbidden ? "/?hata=yetki" : "/?hata=giris"));
                        ctx.HandleResponse();
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(ModeratorPolicy, p => p
                .AddAuthenticationSchemes(CookieScheme)
                .RequireAuthenticatedUser()
                .RequireClaim(RoleClaim, ModeratorRole));
        return services;
    }

    private const string NotModeratorMessage = "Hesabın moderatör rolü yok.";

    /// <summary>Moderatör rolü olmayan hesap için oturum açılmaz (kullanıcı hesabıyla portala girilemez).</summary>
    private static Task TokenValidated(TokenValidatedContext ctx)
    {
        var source = ctx.Principal!;
        var subject = source.FindFirstValue(PatiIzClaims.Subject);
        var email = source.FindFirstValue(PatiIzClaims.Email);
        var isModerator = source.FindAll("roles").Any(c => c.Value == ModeratorRole);
        if (string.IsNullOrEmpty(subject) || !isModerator)
        {
            ctx.Fail(NotModeratorMessage);
            return Task.CompletedTask;
        }

        var claims = new List<Claim>
        {
            new(PatiIzClaims.Subject, subject),
            new(PatiIzClaims.Email, email ?? ""),
            new(RoleClaim, ModeratorRole),
        };
        ctx.Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, OidcScheme, PatiIzClaims.Email, RoleClaim));
        return Task.CompletedTask;
    }
}
