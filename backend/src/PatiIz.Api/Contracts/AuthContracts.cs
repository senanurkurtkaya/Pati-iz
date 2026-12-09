using System.ComponentModel.DataAnnotations;

namespace PatiIz.Api.Contracts;

public sealed record RegisterRequest(
    [Required(ErrorMessage = "E-posta zorunlu."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin."), MaxLength(254)]
    string Email,
    [Required(ErrorMessage = "Şifre zorunlu."), MinLength(8, ErrorMessage = "Şifre en az 8 karakter olmalı."), MaxLength(128)]
    string Password);

public sealed record LoginRequest(
    [Required(ErrorMessage = "E-posta zorunlu."), MaxLength(254)] string Email,
    [Required(ErrorMessage = "Şifre zorunlu."), MaxLength(128)] string Password);

public sealed record CurrentUserResponse(Guid Id, string Email);

public sealed record CsrfTokenResponse(string Token, string HeaderName);
