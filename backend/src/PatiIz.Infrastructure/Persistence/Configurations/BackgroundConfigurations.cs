using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatiIz.Application.Notifications;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;

namespace PatiIz.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.ToTable("outbox_messages");
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).ValueGeneratedNever();
        b.Property(m => m.Type).HasMaxLength(64).IsRequired();
        b.Property(m => m.Payload).HasColumnType("jsonb").IsRequired();
        b.Property(m => m.LastError).HasMaxLength(2000);

        // Worker'ın sorgusu: işlenmemiş, zamanı gelmiş mesajlar (FOR UPDATE SKIP LOCKED).
        b.HasIndex(m => m.AvailableAtUtc)
            .HasDatabaseName("ix_outbox_messages_pending")
            .HasFilter("processed_at_utc IS NULL AND failed_at_utc IS NULL");
        b.HasIndex(m => m.ProcessedAtUtc).HasFilter("processed_at_utc IS NOT NULL");
    }
}

internal sealed class CaseNotificationStateConfiguration : IEntityTypeConfiguration<CaseNotificationState>
{
    public void Configure(EntityTypeBuilder<CaseNotificationState> b)
    {
        b.ToTable("case_notification_states");
        b.HasKey(s => s.CaseId);
        b.Property(s => s.CaseId).ValueGeneratedNever();
        b.HasOne<SearchCase>().WithOne().HasForeignKey<CaseNotificationState>(s => s.CaseId).OnDelete(DeleteBehavior.Cascade);
        b.Property(s => s.Version).IsRowVersion();
        b.Ignore(s => s.IsDigestScheduled);
    }
}
