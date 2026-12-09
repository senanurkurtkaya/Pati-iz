using Microsoft.EntityFrameworkCore;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Media;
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

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
