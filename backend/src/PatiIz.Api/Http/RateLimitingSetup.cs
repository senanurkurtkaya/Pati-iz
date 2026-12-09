using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace PatiIz.Api.Http;

public static class RateLimitPolicies
{
    public const string Sightings = "sightings";
    public const string Auth = "auth";
}

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>IP başına ihbar sayısı (fotoğraflı ya da fotoğrafsız; fotoğraf aynı isteğin parçası).</summary>
    public int SightingPermitLimit { get; set; } = 5;
    public int SightingWindowMinutes { get; set; } = 10;

    /// <summary>IP'den bağımsız, vaka başına pencere içindeki toplam ihbar tavanı.</summary>
    public int SightingPerCasePermitLimit { get; set; } = 60;
    public int AuthPermitLimit { get; set; } = 10;
    public int AuthWindowMinutes { get; set; } = 1;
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
            limiter.AddPolicy(RateLimitPolicies.Auth, ctx => PerIp(ctx, options.AuthPermitLimit, options.AuthWindowMinutes));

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
