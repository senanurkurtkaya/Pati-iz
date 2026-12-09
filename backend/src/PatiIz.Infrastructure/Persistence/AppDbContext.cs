using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Common;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Media;
using PatiIz.Domain.Sightings;
using PatiIz.Infrastructure.Identity;

namespace PatiIz.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IAppDbContext, IDataProtectionKeyContext
{
    /// <summary>sightings tetikleyicisinin kapalı vakada fırlattığı özel SQLSTATE.</summary>
    public const string CaseNotOpenSqlState = "PI409";

    public DbSet<SearchCase> Cases => Set<SearchCase>();
    public DbSet<Sighting> Sightings => Set<Sighting>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    /// <summary>Oturum ve antiforgery çerezlerini şifreleyen anahtarlar; API yeniden başlasa da oturumlar geçerli kalır.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasPostgresExtension("postgis");
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("Kayıt başka bir işlemle değişti. Sayfayı yenileyip tekrar deneyin.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: CaseNotOpenSqlState })
        {
            throw new CaseNotOpenException();
        }
    }
}
