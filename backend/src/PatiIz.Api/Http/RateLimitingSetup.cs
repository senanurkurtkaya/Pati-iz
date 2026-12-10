using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace PatiIz.Api.Http;

public static class RateLimitPolicies
{
    public const string Sightings = "sightings";
    public const string Search = "search";
    public const string Contact = "contact";
    public const string Views = "views";
    public const string Reports = "reports";
}

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>IP başına ihbar sayısı (fotoğraflı ya da fotoğrafsız; fotoğraf aynı isteğin parçası).</summary>
    public int SightingPermitLimit { get; set; } = 5;
    public int SightingWindowMinutes { get; set; } = 10;

    /// <summary>IP'den bağımsız, vaka başına pencere içindeki toplam ihbar tavanı.</summary>
    public int SightingPerCasePermitLimit { get; set; } = 60;

    /// <summary>"Bir hayvan gördüm" araması: IP başına dakikadaki istek.</summary>
    public int SearchPermitLimit { get; set; } = 30;
    public int SearchWindowMinutes { get; set; } = 1;

    /// <summary>İlan sahibinin iletişim bilgisini gösterme: IP başına saatte (numara toplamayı zorlaştırır).</summary>
    public int ContactPermitLimit { get; set; } = 20;
    public int ContactWindowMinutes { get; set; } = 60;

    /// <summary>Görüntülenme sayacı: IP başına dakikada.</summary>
    public int ViewPermitLimit { get; set; } = 30;
    public int ViewWindowMinutes { get; set; } = 1;

    /// <summary>İlan bildirimi: IP başına saatte.</summary>
    public int ReportPermitLimit { get; set; } = 10;
    public int ReportWindowMinutes { get; set; } = 60;
}

public static class RateLimitingSetup
{
    public static IServiceCollection AddPatiIzRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(RateLimitOptions.SectionName).Get<RateLimitOptions>() ?? new();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(RateLimitPolicies.Sightings, ctx => PerIp(ctx, options.SightingPermitLimit, options.SightingWindowMinutes));
            limiter.AddPolicy(RateLimitPolicies.Search, ctx => PerIp(ctx, options.SearchPermitLimit, options.SearchWindowMinutes));
            limiter.AddPolicy(RateLimitPolicies.Contact, ctx => PerIp(ctx, options.ContactPermitLimit, options.ContactWindowMinutes));
            limiter.AddPolicy(RateLimitPolicies.Views, ctx => PerIp(ctx, options.ViewPermitLimit, options.ViewWindowMinutes));
            limiter.AddPolicy(RateLimitPolicies.Reports, ctx => PerIp(ctx, options.ReportPermitLimit, options.ReportWindowMinutes));

            // İkinci savunma hattı: IP sahteciliğinden bağımsız olarak tek bir vakaya gelen ihbar akışını sınırlar.
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                HttpMethods.IsPost(ctx.Request.Method)
                && ctx.Request.Path.StartsWithSegments("/api/public/cases", out var rest)
                && rest.Value?.EndsWith("/sightings", StringComparison.Ordinal) == true
                    ? RateLimitPartition.GetFixedWindowLimiter("case:" + rest.Value, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = options.SightingPerCasePermitLimit,
                        Window = TimeSpan.FromMinutes(options.SightingWindowMinutes),
                        QueueLimit = 0,
                    })
                    : RateLimitPartition.GetNoLimiter("unlimited"));
            limiter.OnRejected = async (context, ct) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();

                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Çok fazla istek",
                        Detail = "Kısa sürede çok fazla istek gönderildi. Lütfen birkaç dakika sonra tekrar deneyin.",
                        Extensions = { ["code"] = "rate_limited" },
                    },
                });
            };
        });
        return services;
    }

    /// <summary>
    /// İstemci IP'si, güvenilen proxy'den gelen X-Forwarded-For işlendiğinde RemoteIpAddress'e yazılır
    /// (bkz. ReverseProxy yapılandırması).
    /// </summary>
    private static RateLimitPartition<string> PerIp(HttpContext ctx, int permits, int windowMinutes) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = TimeSpan.FromMinutes(windowMinutes),
                QueueLimit = 0,
            });
}
