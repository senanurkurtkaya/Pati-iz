using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatiIz.Domain.Cases;

namespace PatiIz.Infrastructure.Persistence.Configurations;

internal sealed class SearchCaseConfiguration : IEntityTypeConfiguration<SearchCase>
{
    public void Configure(EntityTypeBuilder<SearchCase> b)
    {
        b.ToTable("search_cases", t =>
        {
            t.HasCheckConstraint("ck_search_cases_status", "status IN ('Open','Found','Closed','Archived','Removed')");
            t.HasCheckConstraint("ck_search_cases_contact_consent",
                "(contact_phone IS NULL AND contact_email IS NULL) OR contact_consent_at_utc IS NOT NULL");
            t.HasCheckConstraint("ck_search_cases_removal", "status <> 'Removed' OR removal_reason IS NOT NULL");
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
        b.Property(c => c.AreaSearchKey).HasMaxLength(SearchCase.AreaNameMaxLength).IsRequired();
        b.Property(c => c.ContactPhone).HasMaxLength(SearchCase.ContactPhoneMaxLength);
        b.Property(c => c.ContactEmail).HasMaxLength(SearchCase.ContactEmailMaxLength);
        b.Property(c => c.RemovalReason).HasMaxLength(SearchCase.RemovalReasonMaxLength);
        b.Property(c => c.RemovedBySub).HasMaxLength(SearchCase.OwnerSubMaxLength);
        b.Property(c => c.ListedPublicly).HasDefaultValue(true);

        // geography: ileride mesafe sorguları doğrudan metre ile çalışsın.
        b.Property(c => c.LastSeenLocation).HasColumnType("geography (point, 4326)").IsRequired();
        b.HasIndex(c => c.LastSeenLocation).HasMethod("gist");

        // Herkese açık ilan listesi: yalnız açık ilanlar, en yeni önce (imleçli sayfalama).
        b.HasIndex(c => new { c.CreatedAtUtc, c.PublicId })
            .HasDatabaseName("ix_search_cases_open_listing")
            .IsDescending(true, true)
            .HasFilter("status = 'Open' AND listed_publicly");

        // Semt araması: area_search_key LIKE '%kadikoy%' trigram GIN indeksiyle.
        b.HasIndex(c => c.AreaSearchKey)
            .HasDatabaseName("ix_search_cases_area_search")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasFilter("status = 'Open' AND listed_publicly");

        // Hatırlatma/arşiv işi: açık ilanlar onay zamanına göre.
        b.HasIndex(c => c.ActiveSinceUtc).HasFilter("status = 'Open'");

        // Sahip harici kimlik sağlayıcıda (Keycloak): FK yok, `sub` metin olarak saklanır.
        b.Property(c => c.OwnerSub).HasMaxLength(SearchCase.OwnerSubMaxLength).IsRequired();
        b.HasIndex(c => new { c.OwnerSub, c.CreatedAtUtc });

        // Kayıp güncellemelere karşı iyimser eşzamanlılık (PostgreSQL xmin sistem sütunu; migration'da sütun eklenmez).
        b.Property(c => c.Version).IsRowVersion();

        b.Ignore(c => c.IsOpen);
        b.Ignore(c => c.HasPublicContact);
    }
}
