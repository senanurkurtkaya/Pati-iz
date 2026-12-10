namespace PatiIz.Application.Accounts;

/// <summary>
/// Kimlik sağlayıcıdaki hesabın uygulama tarafındaki asgari kopyası: bildirim e-postası için gereken adres.
/// Her girişte ID token'daki değerlerle güncellenir (e-posta Keycloak'ta değişirse sonraki girişte yansır).
/// Şifre, ad veya başka bir profil bilgisi tutulmaz.
/// </summary>
public sealed class OwnerProfile
{
    public const int EmailMaxLength = 320;

    private OwnerProfile() { } // EF Core

    public string Subject { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public bool EmailVerified { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime LastSignInAtUtc { get; private set; }
}

/// <summary>
/// API oturumu (BFF). Çerez yalnız <see cref="Id"/>'yi taşır; kimlik bilgisi ve Keycloak token'ları
/// şifrelenmiş olarak burada durur, tarayıcıya hiç ulaşmaz. Hesap silindiğinde tüm oturumlar anında düşer.
/// </summary>
public sealed class AuthSession
{
    private AuthSession() { } // EF Core

    public AuthSession(Guid id, string subject, byte[] ticket, DateTime createdAtUtc, DateTime? expiresAtUtc)
    {
        Id = id;
        Subject = subject;
        Ticket = ticket;
        CreatedAtUtc = createdAtUtc;
        LastRenewedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    public Guid Id { get; private set; }
    public string Subject { get; private set; } = null!;

    /// <summary>Data Protection ile şifrelenmiş AuthenticationTicket.</summary>
    public byte[] Ticket { get; private set; } = null!;

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime LastRenewedAtUtc { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }

    public void Renew(byte[] ticket, DateTime nowUtc, DateTime? expiresAtUtc)
    {
        Ticket = ticket;
        LastRenewedAtUtc = nowUtc;
        ExpiresAtUtc = expiresAtUtc;
    }
}
