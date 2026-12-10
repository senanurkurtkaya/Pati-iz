using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Sightings;

namespace PatiIz.Infrastructure.Persistence.Configurations;

internal sealed class SightingConfiguration : IEntityTypeConfiguration<Sighting>
{
    public void Configure(EntityTypeBuilder<Sighting> b)
    {
        b.ToTable("sightings", t =>
        {
            t.HasCheckConstraint("ck_sightings_status", "status IN ('Pending','Relevant','Dismissed')");
            // İletişim bilgisi yalnız rıza kaydıyla birlikte var olabilir.
            t.HasCheckConstraint("ck_sightings_contact_consent",
                "reporter_contact IS NULL OR contact_consent_at_utc IS NOT NULL");
            // Konum yalnız saklama süresi dolduğunda silinir.
            t.HasCheckConstraint("ck_sightings_location_erased",
                "location IS NOT NULL OR location_erased_at_utc IS NOT NULL");
        });

        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Note).HasMaxLength(Sighting.NoteMaxLength);
        b.Property(s => s.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(s => s.ReporterContact).HasMaxLength(Sighting.ReporterContactMaxLength);
        b.Property(s => s.Location).HasColumnType("geography (point, 4326)");
        b.HasIndex(s => s.Location).HasMethod("gist");

        b.HasOne<SearchCase>().WithMany().HasForeignKey(s => s.CaseId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(s => new { s.CaseId, s.SeenAtUtc });
    }
}
