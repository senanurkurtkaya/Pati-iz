using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PatiIz.Application.Accounts;
using PatiIz.Application.Cases;
using PatiIz.Application.Notifications;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Media;
using PatiIz.Domain.Moderation;
using PatiIz.Domain.Sightings;

namespace PatiIz.Application.Abstractions;

/// <summary>
/// Application katmanının EF Core'a bakan yüzü. Generic repository yerine DbSet'ler doğrudan kullanılır.
/// SaveChangesAsync, veritabanı kaynaklı iş kuralı ihlallerini domain/uygulama istisnalarına çevirir.
/// </summary>
public interface IAppDbContext
{
    DbSet<SearchCase> Cases { get; }
    DbSet<Sighting> Sightings { get; }
    DbSet<MediaAsset> MediaAssets { get; }
    DbSet<CaseReport> CaseReports { get; }
    DbSet<CaseViewCounter> CaseViewCounters { get; }

    /// <summary>İş kaydıyla aynı transaction'da yazılan, worker'ın işleyeceği mesajlar.</summary>
    DbSet<OutboxMessage> OutboxMessages { get; }

    DbSet<CaseNotificationState> CaseNotificationStates { get; }

    /// <summary>Sahibin bildirim e-postası (her girişte Keycloak ID token'ından güncellenir).</summary>
    DbSet<OwnerProfile> OwnerProfiles { get; }

    /// <summary>BFF oturumları; çerez yalnız oturum kimliğini taşır.</summary>
    DbSet<AuthSession> AuthSessions { get; }

    /// <summary>Birden fazla SaveChanges'i tek transaction'da toplamak için.</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
