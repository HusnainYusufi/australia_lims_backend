using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PracticePlatform.Domain.Organisations;

namespace PracticePlatform.Infrastructure.Persistence.Configurations;

internal sealed class OrganisationConfiguration : IEntityTypeConfiguration<Organisation>
{
    public void Configure(EntityTypeBuilder<Organisation> builder)
    {
        builder.ToTable("organisations");
        builder.ConfigureTenantScoped();
        builder.Property(o => o.Name).HasMaxLength(200);
        builder.Property(o => o.Abn).HasMaxLength(11);
        builder.Property(o => o.HpiO).HasMaxLength(16);
        builder.Property(o => o.Phone).HasMaxLength(32);
        builder.Property(o => o.Email).HasMaxLength(320);

        builder.HasMany(o => o.PracticeGroups)
            .WithOne()
            .HasForeignKey(g => g.OrganisationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PracticeGroupConfiguration : IEntityTypeConfiguration<PracticeGroup>
{
    public void Configure(EntityTypeBuilder<PracticeGroup> builder)
    {
        builder.ToTable("practice_groups");
        builder.ConfigureTenantScoped();
        builder.Property(g => g.Name).HasMaxLength(200);

        builder.HasMany(g => g.Locations)
            .WithOne()
            .HasForeignKey(l => l.PracticeGroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PracticeLocationConfiguration : IEntityTypeConfiguration<PracticeLocation>
{
    public void Configure(EntityTypeBuilder<PracticeLocation> builder)
    {
        builder.ToTable("practice_locations");
        builder.ConfigureTenantScoped();
        builder.Property(l => l.Name).HasMaxLength(200);
        builder.Property(l => l.MinorId).HasMaxLength(16);
        builder.Property(l => l.HpiO).HasMaxLength(16);
        builder.Property(l => l.AddressLine1).HasMaxLength(200);
        builder.Property(l => l.AddressLine2).HasMaxLength(200);
        builder.Property(l => l.Suburb).HasMaxLength(100);
        builder.Property(l => l.State).HasConversion<string>().HasMaxLength(3);
        builder.Property(l => l.Postcode).HasMaxLength(4);
        builder.Property(l => l.Phone).HasMaxLength(32);
        builder.Property(l => l.Email).HasMaxLength(320);
        builder.Property(l => l.TimeZoneId).HasMaxLength(64);

        builder.HasMany(l => l.Rooms)
            .WithOne()
            .HasForeignKey(r => r.PracticeLocationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("rooms");
        builder.ConfigureTenantScoped();
        builder.Property(r => r.Name).HasMaxLength(100);
    }
}
