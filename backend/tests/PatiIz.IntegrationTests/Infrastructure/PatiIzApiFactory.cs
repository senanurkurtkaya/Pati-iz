using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PatiIz.IntegrationTests.Infrastructure;

/// <summary>Gerçek konteynerlere bağlanan API. Ayarlar UseSetting ile Program.cs'ten önce görünür olur.</summary>
public sealed class PatiIzApiFactory(ContainersFixture containers, IDictionary<string, string?>? overrides = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Database"] = containers.DatabaseConnectionString,
            ["Storage:ServiceUrl"] = containers.MinioUrl,
            ["Storage:AccessKey"] = ContainersFixture.MinioUser,
            ["Storage:SecretKey"] = ContainersFixture.MinioPassword,
            ["Storage:Bucket"] = ContainersFixture.Bucket,
            ["Database:ApplyMigrationsOnStartup"] = "true",
            ["Auth:SecureCookies"] = "false",
            ["Http:RequireHttps"] = "false",
            ["RateLimiting:SightingPermitLimit"] = "1000",
            ["RateLimiting:AuthPermitLimit"] = "1000",
            ["RateLimiting:SightingPerCasePermitLimit"] = "1000",
        };
        foreach (var (key, value) in overrides ?? new Dictionary<string, string?>())
            settings[key] = value;

        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);
    }
}
