using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PracticePlatform.Domain.Identity;

namespace PracticePlatform.Infrastructure.Persistence.Configurations;

internal sealed class PlatformOperatorConfiguration : IEntityTypeConfiguration<PlatformOperator>
{
    public void Configure(EntityTypeBuilder<PlatformOperator> builder)
    {
        builder.ToTable("platform_operators");
        builder.Property(o => o.Email).HasMaxLength(320);
        builder.Property(o => o.NormalizedEmail).HasMaxLength(320);
        builder.Property(o => o.GivenName).HasMaxLength(100);
        builder.Property(o => o.FamilyName).HasMaxLength(100);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(o => o.PasswordHash).HasMaxLength(500);
        builder.Property(o => o.SecurityStamp).HasMaxLength(64);

        // Operator emails are globally unique — unlike tenant users.
        builder.HasIndex(o => o.NormalizedEmail).IsUnique();
    }
}

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");
        builder.Property(s => s.SubjectType).HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.RefreshTokenHash).HasMaxLength(64);
        builder.Property(s => s.PriorRefreshTokenHash).HasMaxLength(64);
        builder.Property(s => s.RevokedReason).HasConversion<string>().HasMaxLength(32);
        builder.Property(s => s.Ip).HasMaxLength(64);
        builder.Property(s => s.UserAgent).HasMaxLength(256);

        builder.HasIndex(s => s.RefreshTokenHash).IsUnique();
        builder.HasIndex(s => s.PriorRefreshTokenHash);
        builder.HasIndex(s => new { s.SubjectType, s.SubjectId });

        builder.Ignore(s => s.IsRevoked);
    }
}
