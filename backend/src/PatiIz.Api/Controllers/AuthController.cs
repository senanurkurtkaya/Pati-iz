using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PatiIz.Api.Contracts;
using PatiIz.Api.Http;
using PatiIz.Infrastructure.Identity;

namespace PatiIz.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IAntiforgery antiforgery,
    TimeProvider clock) : ControllerBase
{
    /// <summary>
    /// Antiforgery çerezini yazar ve isteğe eklenecek token'ı döner.
    /// Token kimliğe bağlı olduğundan giriş/çıkıştan sonra yeniden alınmalıdır.
    /// </summary>
    [HttpGet("csrf")]
    public ActionResult<CsrfTokenResponse> Csrf()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new CsrfTokenResponse(tokens.RequestToken!, tokens.HeaderName!);
    }

    [HttpPost("register")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<CurrentUserResponse>> Register(RegisterRequest request)
    {
        var email = request.Email.Trim();
        var user = new AppUser { UserName = email, Email = email, CreatedAtUtc = clock.GetUtcNow().UtcDateTime };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(error.Code.Contains("Password") ? "password" : "email", Translate(error));
            return ValidationProblem(ModelState);
        }

        await signIn.SignInAsync(user, isPersistent: true);
        return StatusCode(StatusCodes.Status201Created, new CurrentUserResponse(user.Id, user.Email!));
    }

    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<CurrentUserResponse>> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is not null)
        {
            var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
            if (result.Succeeded) return new CurrentUserResponse(user.Id, user.Email!);
            if (result.IsLockedOut)
                return Problem(statusCode: 429, title: "Hesap geçici olarak kilitlendi",
                    detail: "Çok fazla hatalı deneme yapıldı. Birkaç dakika sonra tekrar deneyin.");
        }

        return Problem(statusCode: 401, title: "Giriş başarısız", detail: "E-posta veya şifre hatalı.");
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<CurrentUserResponse>> Me()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        return new CurrentUserResponse(user.Id, user.Email!);
    }

    private static string Translate(IdentityError error) => error.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Bu e-posta ile zaten bir hesap var.",
        "InvalidEmail" or "InvalidUserName" => "Geçerli bir e-posta girin.",
        "PasswordTooShort" => "Şifre en az 8 karakter olmalı.",
        "PasswordRequiresDigit" => "Şifre en az bir rakam içermeli.",
        "PasswordRequiresLower" => "Şifre en az bir küçük harf içermeli.",
        _ => error.Description,
    };
}
