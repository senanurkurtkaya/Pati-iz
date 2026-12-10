using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Accounts;
using PatiIz.Application.Cases;
using PatiIz.Application.Common;
using PatiIz.Application.Notifications;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Media;
using PatiIz.Domain.Moderation;
using PatiIz.Domain.Sightings;

namespace PatiIz.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IAppDbContext, IDataProtectionKeyContext
{
    /// <summary>sightings tetikleyicisinin kapalı vakada fırlattığı özel SQLSTATE.</summary>
    public const string CaseNotOpenSqlState = "PI409";

    public DbSet<SearchCase> Cases => Set<SearchCase>();
    public DbSet<Sighting> Sightings => Set<Sighting>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<CaseReport> CaseReports => Set<CaseReport>();
    public DbSet<CaseViewCounter> CaseViewCounters => Set<CaseViewCounter>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<CaseNotificationState> CaseNotificationStates => Set<CaseNotificationState>();
    public DbSet<OwnerProfile> OwnerProfiles => Set<OwnerProfile>();
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    /// <summary>Oturum ve antiforgery çerezlerini şifreleyen anahtarlar; API yeniden başlasa da oturumlar geçerli kalır.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasPostgresExtension("postgis");
        builder.HasPostgresExtension("pg_trgm"); // semt araması (LIKE %...%) için trigram indeksi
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
