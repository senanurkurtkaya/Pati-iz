using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using PatiIz.Api.Http;
using PatiIz.Application;
using PatiIz.Infrastructure;
using PatiIz.Infrastructure.Persistence;

// Form alanlarındaki ondalık sayılar (enlem/boylam) sunucu dilinden bağımsız "." ile çözülsün.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

var secureCookies = config.GetValue("Auth:SecureCookies", true);
var requireHttps = config.GetValue("Http:RequireHttps", true);

builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = UploadLimits.DefaultRequestBytes);

builder.Services.AddApplication(config);
builder.Services.AddInfrastructure(config);

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    ctx.ProblemDetails.Extensions.Remove("traceId"));
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-XSRF-TOKEN";
    o.Cookie.Name = "patiiz.af";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddControllers(o => o.Filters.Add<AntiforgeryFilter>())
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Kimlik: Keycloak (OIDC, BFF). Ayrıntılar ve gerekçe: Http/AuthSetup.cs
builder.Services.AddPatiIzAuthentication(config);
builder.Services.AddPatiIzAdminAuthentication(config);
builder.Services.AddAuthorization();
builder.Services.AddPatiIzRateLimiting(config);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    // Compose'da API yalnız frontend proxy'sinin arkasında; hangi ağların güvenileceği yapılandırmadan gelir.
    if (config.GetValue("ReverseProxy:TrustAllProxies", false))
    {
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    }
});

var app = builder.Build();

if (config.GetValue("Database:ApplyMigrationsOnStartup", false))
{
    // EF Core 9+ migration kilidi kullanır; boş veya güncel veritabanında tekrar çalıştırmak güvenlidir.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (requireHttps)
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    await next();
});

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });
app.MapControllers();

app.Run();

public partial class Program;
