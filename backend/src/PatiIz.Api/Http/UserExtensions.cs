using System.Globalization;
using System.Security.Claims;

namespace PatiIz.Api.Http;

/// <summary>Oturumdaki asgari kimlik (bkz. <see cref="AuthSetup"/>): yalnız bu dört talep taşınır.</summary>
public static class PatiIzClaims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string EmailVerified = "email_verified";
    /// <summary>Kullanıcının Keycloak'ta en son kimliğini doğruladığı an (Unix saniye).</summary>
    public const string AuthTime = "auth_time";
}

public static class UserExtensions
{
    public static string GetSubject(this ClaimsPrincipal user) =>
        user.FindFirstValue(PatiIzClaims.Subject)
        ?? throw new InvalidOperationException("Kimliği doğrulanmış kullanıcı bekleniyordu.");

    public static string GetEmail(this ClaimsPrincipal user) => user.FindFirstValue(PatiIzClaims.Email) ?? "";

    public static DateTimeOffset? GetAuthTime(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(PatiIzClaims.AuthTime), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
