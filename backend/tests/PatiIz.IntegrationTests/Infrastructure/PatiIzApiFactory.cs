using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using PatiIz.Application.Abstractions;
using PatiIz.Infrastructure.Keycloak;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using PatiIz.Api.Http;
using PatiIz.Infrastructure.Outbox;

namespace PatiIz.IntegrationTests.Infrastructure;

/// <summary>
/// Gerçek konteynerlere bağlanan API. Ayarlar UseSetting ile Program.cs'ten önce görünür olur.
/// E-postalar <see cref="Emails"/>'te toplanır; saat <see cref="Clock"/> ile ileri sarılabilir;
/// worker'ın yaptığı işi <see cref="ProcessOutboxAsync"/> aynı süreçte yapar.
/// </summary>
public sealed class PatiIzApiFactory(ContainersFixture containers, IDictionary<string, string?>? overrides = null)
    : WebApplicationFactory<Program>
{
    public FakeEmailSender Emails { get; } = new();
    /// <summary>Her okumada 1 ms ilerler: aynı testte oluşan kayıtların zamanları sıralı kalır.</summary>
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow) { AutoAdvanceAmount = TimeSpan.FromMilliseconds(1) };
    public CapturingLoggerProvider Logs { get; } = new();
    public ContainersFixture Containers => containers;

    /// <summary>Kimlik sağlayıcıda sonraki bu kadar hesap silme çağrısı başarısız olur.</summary>
    public int IdentityFailures { get; set; }

    /// <summary>API'nin Keycloak'a gönderdiği PAR istek gövdeleri (form-urlencoded), sırayla.</summary>
    public System.Collections.Concurrent.ConcurrentQueue<string> PushedAuthorizationRequests { get; } = new();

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
            ["RateLimiting:SearchPermitLimit"] = "1000",
            ["RateLimiting:SightingPerCasePermitLimit"] = "1000",
            ["RateLimiting:ContactPermitLimit"] = "1000",
            ["RateLimiting:ViewPermitLimit"] = "1000",
            ["RateLimiting:ReportPermitLimit"] = "1000",
            ["App:PublicBaseUrl"] = ContainersFixture.PublicBaseUrl,
            ["Auth:Authority"] = containers.Issuer,
            ["Auth:ClientId"] = "pati-iz-bff",
            ["Auth:ClientSecret"] = ContainersFixture.BffClientSecret,
            ["Auth:RequireHttpsMetadata"] = "false",
            ["AdminPortal:PublicBaseUrl"] = ContainersFixture.PublicBaseUrl,
            ["AdminPortal:ClientId"] = "pati-iz-admin-portal",
            ["AdminPortal:ClientSecret"] = ContainersFixture.AdminPortalClientSecret,
            ["KeycloakAdmin:BaseUrl"] = containers.KeycloakUrl,
            ["KeycloakAdmin:Realm"] = "pati-iz",
            ["KeycloakAdmin:ClientId"] = "pati-iz-account-admin",
            ["KeycloakAdmin:ClientSecret"] = ContainersFixture.AdminClientSecret,
            // Tüm logları topla: iletişim bilgisinin hiçbir seviyede yazılmadığı doğrulanabilsin.
            ["Logging:LogLevel:Default"] = "Trace",
        };
        foreach (var (key, value) in overrides ?? new Dictionary<string, string?>())
            settings[key] = value;

        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);

        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            // Keycloak backchannel isteklerini (PAR, token) kaydeder; tarayıcı adresinde görünmeyen parametreleri doğrulamak için.
            services.PostConfigureAll<OpenIdConnectOptions>(o => o.Backchannel = new HttpClient(new RecordingHandler(this)) { Timeout = TimeSpan.FromSeconds(30) });
            services.AddSingleton<IEmailSender>(Emails);
            services.AddSingleton<TimeProvider>(Clock);
            // Gerçek Keycloak adaptörü; IdentityFailures > 0 iken önündeki çağrılar başarısız olur (outbox yeniden denemesi).
            services.AddScoped<IIdentityProviderAccountDeleter>(sp => new FlakyAccountDeleter(
                ActivatorUtilities.CreateInstance<KeycloakAccountDeleter>(sp,
                    sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(KeycloakAccountDeleter))),
                this));
        });
    }

    /// <summary>Worker'ın yaptığı gibi zamanı gelmiş tüm outbox mesajlarını işler.</summary>
    public Task<int> ProcessOutboxAsync() =>
        Services.GetRequiredService<OutboxProcessor>().ProcessPendingAsync(1000, CancellationToken.None);

    public T Resolve<T>(out AsyncServiceScope scope) where T : notnull
    {
        scope = Services.CreateAsyncScope();
        return scope.ServiceProvider.GetRequiredService<T>();
    }
}

public sealed class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public IReadOnlyList<EmailMessage> Sent => _sent.ToArray();

    public IReadOnlyList<EmailMessage> To(string address) =>
        _sent.Where(m => string.Equals(m.To, address, StringComparison.OrdinalIgnoreCase)).ToArray();

    /// <summary>Sonraki bu kadar gönderim SMTP hatası gibi başarısız olur.</summary>
    public int FailNext { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (FailNext > 0)
        {
            FailNext--;
            throw new IOException("SMTP sunucusuna ulaşılamadı (test).");
        }
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }
}

/// <summary>Uygulamanın yazdığı tüm log satırlarını (mesaj + istisna) bellekte toplar.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IReadOnlyList<string> Lines => _lines.ToArray();

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _lines);

    public void Dispose() { }

    private sealed class Logger(string category, ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var structured = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? string.Join(" ", pairs.Select(p => $"{p.Key}={p.Value}"))
                : "";
            lines.Enqueue($"{logLevel} {category}: {formatter(state, exception)} {structured} {exception}");
        }
    }
}

public sealed class FlakyAccountDeleter(IIdentityProviderAccountDeleter inner, PatiIzApiFactory factory) : IIdentityProviderAccountDeleter
{
    public Task DeleteAccountAsync(string subject, CancellationToken cancellationToken)
    {
        if (factory.IdentityFailures > 0)
        {
            factory.IdentityFailures--;
            throw new HttpRequestException("Keycloak'a ulaşılamadı (test).");
        }
        return inner.DeleteAccountAsync(subject, cancellationToken);
    }
}

/// <summary>OIDC backchannel'ı: PAR gövdelerini kaydeder, isteği değiştirmeden iletir.</summary>
public sealed class RecordingHandler(PatiIzApiFactory factory) : DelegatingHandler(new HttpClientHandler())
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.RequestUri!.AbsolutePath.EndsWith("/protocol/openid-connect/ext/par/request", StringComparison.Ordinal)
            && request.Content is not null)
        {
            factory.PushedAuthorizationRequests.Enqueue(Uri.UnescapeDataString((await request.Content.ReadAsStringAsync(ct)).Replace('+', ' ')));
        }
        return await base.SendAsync(request, ct);
    }
}
