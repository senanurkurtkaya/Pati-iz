using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using PatiIz.Application.Accounts;
using PatiIz.Infrastructure.Persistence;

namespace PatiIz.Api.Http;

/// <summary>
/// Çerez oturumlarını PostgreSQL'de tutar (<c>auth_sessions</c>). Çerez yalnız rastgele oturum kimliğini taşır;
/// kimlik talepleri ve Keycloak token'ları Data Protection ile şifrelenmiş olarak veritabanında kalır.
/// Kazanımlar: token'lar tarayıcıya ulaşmaz, çerez küçük kalır, hesap silindiğinde tüm cihazlardaki oturumlar
/// satırlar silindiği anda geçersizleşir.
/// </summary>
public sealed class DbTicketStore(IServiceScopeFactory scopes, IDataProtectionProvider dataProtection, TimeProvider clock)
    : ITicketStore
{
    private readonly IDataProtector _protector = dataProtection.CreateProtector("PatiIz.AuthSessions.v1");

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var subject = ticket.Principal.FindFirst(PatiIzClaims.Subject)?.Value
                      ?? throw new InvalidOperationException("Oturum bileti 'sub' içermiyor.");
        var session = new AuthSession(
            Guid.CreateVersion7(), subject, Protect(ticket), clock.GetUtcNow().UtcDateTime,
            ticket.Properties.ExpiresUtc?.UtcDateTime);

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AuthSessions.Add(session);
        await db.SaveChangesAsync();
        return session.Id.ToString("N");
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        if (!Guid.TryParseExact(key, "N", out var id)) return;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.AuthSessions.SingleOrDefaultAsync(s => s.Id == id);
        if (session is null) return; // hesap silinmiş veya oturum kapatılmış: yeniden oluşturulmaz
        session.Renew(Protect(ticket), clock.GetUtcNow().UtcDateTime, ticket.Properties.ExpiresUtc?.UtcDateTime);
        await db.SaveChangesAsync();
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        if (!Guid.TryParseExact(key, "N", out var id)) return null;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.AuthSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id);
        if (session is null) return null;
        if (session.ExpiresAtUtc is { } expires && expires <= clock.GetUtcNow().UtcDateTime) return null;

        try
        {
            return TicketSerializer.Default.Deserialize(_protector.Unprotect(session.Ticket));
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null; // anahtar halkası değişti: oturum geçersiz, kullanıcı yeniden giriş yapar
        }
    }

    public async Task RemoveAsync(string key)
    {
        if (!Guid.TryParseExact(key, "N", out var id)) return;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.AuthSessions.Where(s => s.Id == id).ExecuteDeleteAsync();
    }

    private byte[] Protect(AuthenticationTicket ticket) => _protector.Protect(TicketSerializer.Default.Serialize(ticket));
}
