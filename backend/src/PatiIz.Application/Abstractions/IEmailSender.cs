namespace PatiIz.Application.Abstractions;

/// <summary>
/// E-posta gönderimi. Uygulama sağlayıcıyı bilmez; Infrastructure'daki SMTP adaptörü
/// yerelde Mailpit'e, production'da yapılandırılan sağlayıcıya (Resend, Postmark, SES…) gönderir.
/// Hesap e-postaları (doğrulama, şifre sıfırlama) Keycloak'ın kendi SMTP ayarıyla gönderilir.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record EmailMessage(string To, string Subject, string TextBody, string? HtmlBody = null);

/// <summary>
/// Hesabı kimlik sağlayıcıdan siler (Faz 2: Keycloak Admin API). Uygulama verisi silinip commit edildikten
/// sonra çağrılır; başarısız olursa outbox üzerinden yeniden denenir. Bu yüzden idempotent olmalıdır:
/// hesap zaten yoksa başarı sayılır.
/// </summary>
public interface IIdentityProviderAccountDeleter
{
    Task DeleteAccountAsync(string subject, CancellationToken cancellationToken);
}
