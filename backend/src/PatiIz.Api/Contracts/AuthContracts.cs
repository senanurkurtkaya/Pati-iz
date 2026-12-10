namespace PatiIz.Api.Contracts;

/// <param name="Id">Keycloak `sub` (değişmez kullanıcı kimliği).</param>
public sealed record CurrentUserResponse(string Id, string Email);

/// <param name="LogoutUrl">
/// Tarayıcının açacağı Keycloak oturum kapatma adresi (SSO oturumu da kapanır, sonra uygulamaya döner).
/// </param>
public sealed record LogoutResponse(string LogoutUrl);

public sealed record CsrfTokenResponse(string Token, string HeaderName);
