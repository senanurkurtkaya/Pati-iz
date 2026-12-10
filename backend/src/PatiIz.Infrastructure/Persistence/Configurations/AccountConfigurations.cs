using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PatiIz.Application.Accounts;
using PatiIz.Domain.Cases;

namespace PatiIz.Infrastructure.Persistence.Configurations;

internal sealed class OwnerProfileConfiguration : IEntityTypeConfiguration<OwnerProfile>
{
    public void Configure(EntityTypeBuilder<OwnerProfile> b)
    {
        b.ToTable("owner_profiles");
        b.HasKey(p => p.Subject);
        b.Property(p => p.Subject).HasMaxLength(SearchCase.OwnerSubMaxLength);
        b.Property(p => p.Email).HasMaxLength(OwnerProfile.EmailMaxLength).IsRequired();
    }
}

internal sealed class AuthSessionConfiguration : IEntityTypeConfiguration<AuthSession>
{
    public void Configure(EntityTypeBuilder<AuthSession> b)
    {
        b.ToTable("auth_sessions");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Subject).HasMaxLength(SearchCase.OwnerSubMaxLength).IsRequired();
        b.Property(s => s.Ticket).IsRequired();
        b.HasIndex(s => s.Subject);
        b.HasIndex(s => s.ExpiresAtUtc);
    }
}
