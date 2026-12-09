using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Media;
using PatiIz.Domain.Sightings;

namespace PatiIz.Infrastructure.Persistence.Configurations;

internal sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> b)
    {
        b.ToTable("media_assets", t =>
        {
            // Bir dosya tam olarak bir vakaya VEYA bir ihbara bağlıdır.
            t.HasCheckConstraint("ck_media_assets_single_owner", "num_nonnulls(case_id, sighting_id) = 1");
            t.HasCheckConstraint("ck_media_assets_size", "size_bytes > 0 AND width > 0 AND height > 0");
        });

        b.HasKey(m => m.Id);
        b.Property(m => m.Id).ValueGeneratedNever();
        b.Property(m => m.StorageKey).HasMaxLength(200).IsRequired();
        b.HasIndex(m => m.StorageKey).IsUnique();
        b.Property(m => m.ContentType).HasMaxLength(64).IsRequired();

        b.HasOne<SearchCase>().WithMany().HasForeignKey(m => m.CaseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sighting>().WithMany().HasForeignKey(m => m.SightingId).OnDelete(DeleteBehavior.Restrict);

        // İlk sürüm: vaka başına bir ilan fotoğrafı, ihbar başına en fazla bir fotoğraf.
        b.HasIndex(m => m.CaseId).IsUnique().HasFilter("case_id IS NOT NULL");
        b.HasIndex(m => m.SightingId).IsUnique().HasFilter("sighting_id IS NOT NULL");
    }
}
