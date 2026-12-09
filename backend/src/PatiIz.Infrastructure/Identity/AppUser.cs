using Microsoft.AspNetCore.Identity;

namespace PatiIz.Infrastructure.Identity;

/// <summary>Hayvan sahibi hesabı. Domain varlıkları kullanıcıya yalnızca OwnerId ile bağlanır.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public DateTime CreatedAtUtc { get; set; }
}
