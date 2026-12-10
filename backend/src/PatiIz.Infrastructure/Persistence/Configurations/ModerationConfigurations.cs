using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatiIz.Application.Cases;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Moderation;

namespace PatiIz.Infrastructure.Persistence.Configurations;

internal sealed class CaseReportConfiguration : IEntityTypeConfiguration<CaseReport>
{
    public void Configure(EntityTypeBuilder<CaseReport> b)
    {
        b.ToTable("case_reports", t =>
        {
            t.HasCheckConstraint("ck_case_reports_reason",
                "reason IN ('Fake','Inappropriate','AlreadyFound','Duplicate','Other')");
            t.HasCheckConstraint("ck_case_reports_resolution",
                "(resolved_at_utc IS NULL AND resolution IS NULL) OR (resolved_at_utc IS NOT NULL AND resolution IS NOT NULL)");
        });
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.HasOne<SearchCase>().WithMany().HasForeignKey(r => r.CaseId).OnDelete(DeleteBehavior.Cascade);
        b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(16);
        b.Property(r => r.Resolution).HasConversion<string>().HasMaxLength(16);
        b.Property(r => r.Note).HasMaxLength(CaseReport.NoteMaxLength);
        b.Property(r => r.ResolvedBySub).HasMaxLength(CaseReport.ModeratorSubMaxLength);
        b.HasIndex(r => r.CaseId);
        // Moderasyon kuyruğu: bekleyen bildirimler, eskiden yeniye.
        b.HasIndex(r => r.CreatedAtUtc).HasDatabaseName("ix_case_reports_pending").HasFilter("resolved_at_utc IS NULL");
        b.Ignore(r => r.IsPending);
    }
}

internal sealed class CaseViewCounterConfiguration : IEntityTypeConfiguration<CaseViewCounter>
{
    public void Configure(EntityTypeBuilder<CaseViewCounter> b)
    {
        b.ToTable("case_view_counters", t => t.HasCheckConstraint("ck_case_view_counters_views", "views >= 0"));
        b.HasKey(v => v.CaseId);
        b.Property(v => v.CaseId).ValueGeneratedNever();
        b.HasOne<SearchCase>().WithOne().HasForeignKey<CaseViewCounter>(v => v.CaseId).OnDelete(DeleteBehavior.Cascade);
    }
}
