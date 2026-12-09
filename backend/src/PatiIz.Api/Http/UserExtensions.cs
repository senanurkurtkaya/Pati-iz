using System.Security.Claims;

namespace PatiIz.Api.Http;

public static class UserExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? throw new InvalidOperationException("Kimliği doğrulanmış kullanıcı bekleniyordu."));
}
