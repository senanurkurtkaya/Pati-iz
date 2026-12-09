using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatiIz.Domain.Cases;
using PatiIz.Infrastructure.Identity;

namespace PatiIz.Infrastructure.Persistence.Configurations;

internal sealed class SearchCaseConfiguration : IEntityTypeConfiguration<SearchCase>
{
    public void Configure(EntityTypeBuilder<SearchCase> b)
    {
        b.ToTable("search_cases", t =>
        {
            t.HasCheckConstraint("ck_search_cases_status", "status IN ('Open','Found','Closed')");
            t.HasCheckConstraint("ck_search_cases_species", "species IN ('Cat','Dog')");
            t.HasCheckConstraint("ck_search_cases_closed_at",
                "(status = 'Open' AND closed_at_utc IS NULL) OR (status <> 'Open' AND closed_at_utc IS NOT NULL)");
        });

        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.Property(c => c.PublicId).HasMaxLength(PublicIdGenerator.Length).IsRequired();
        b.HasIndex(c => c.PublicId).IsUnique();

        b.Property(c => c.PetName).HasMaxLength(SearchCase.PetNameMaxLength).IsRequired();
        b.Property(c => c.Species).HasConversion<string>().HasMaxLength(16);
        b.Property(c => c.Description).HasMaxLength(SearchCase.DescriptionMaxLength);
        b.Property(c => c.AreaName).HasMaxLength(SearchCase.AreaNameMaxLength).IsRequired();
        b.Property(c => c.Status).HasConversion<string>().HasMaxLength(16);

        // geography: ileride mesafe sorguları doğrudan metre ile çalışsın.
        b.Property(c => c.LastSeenLocation).HasColumnType("geography (point, 4326)").IsRequired();
        b.HasIndex(c => c.LastSeenLocation).HasMethod("gist");

        b.HasOne<AppUser>().WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(c => new { c.OwnerId, c.CreatedAtUtc });

        // Kayıp güncellemelere karşı iyimser eşzamanlılık (PostgreSQL xmin).
        b.Property<uint>("Version").IsRowVersion();

        b.Ignore(c => c.IsOpen);
    }
}
