using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Domain.Organisations;

namespace PracticePlatform.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.ConfigureTenantScoped();
        builder.Property(u => u.Email).HasMaxLength(320);
        builder.Property(u => u.NormalizedEmail).HasMaxLength(320);
        builder.Property(u => u.GivenName).HasMaxLength(100);
        builder.Property(u => u.FamilyName).HasMaxLength(100);
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(u => u.PasswordHash).HasMaxLength(500);
        builder.Property(u => u.MfaSecret).HasMaxLength(500);
        builder.Property(u => u.SecurityStamp).HasMaxLength(64);

        builder.HasIndex(u => new { u.TenantId, u.Email }).IsUnique();
        builder.HasIndex(u => new { u.TenantId, u.NormalizedEmail }).IsUnique();

        builder.HasMany(u => u.LocationRoles)
            .WithOne()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UserLocationRoleConfiguration : IEntityTypeConfiguration<UserLocationRole>
{
    public void Configure(EntityTypeBuilder<UserLocationRole> builder)
    {
        builder.ToTable("user_location_roles");
        builder.ConfigureTenantScoped();
        builder.Property(r => r.Role).HasConversion<string>().HasMaxLength(32);

        builder.HasIndex(r => new { r.UserId, r.PracticeLocationId, r.Role }).IsUnique();
        builder.HasOne<PracticeLocation>()
            .WithMany()
            .HasForeignKey(r => r.PracticeLocationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
