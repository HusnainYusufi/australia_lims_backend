using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PracticePlatform.Domain.Organisations;
using PracticePlatform.Domain.Providers;

namespace PracticePlatform.Infrastructure.Persistence.Configurations;

internal sealed class ProviderConfiguration : IEntityTypeConfiguration<Provider>
{
    public void Configure(EntityTypeBuilder<Provider> builder)
    {
        builder.ToTable("providers");
        builder.ConfigureTenantScoped();
        builder.Property(p => p.GivenName).HasMaxLength(100);
        builder.Property(p => p.FamilyName).HasMaxLength(100);
        builder.Property(p => p.AhpraNumber).HasMaxLength(16);
        builder.Property(p => p.HpiI).HasMaxLength(16);
        builder.Property(p => p.PrescriberNumber).HasMaxLength(16);
        builder.Property(p => p.Specialty).HasMaxLength(100);

        builder.HasMany(p => p.Locations)
            .WithOne()
            .HasForeignKey(pl => pl.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProviderLocationConfiguration : IEntityTypeConfiguration<ProviderLocation>
{
    public void Configure(EntityTypeBuilder<ProviderLocation> builder)
    {
        builder.ToTable("provider_locations");
        builder.ConfigureTenantScoped();
        builder.Property(pl => pl.MedicareProviderNumber).HasMaxLength(16);

        builder.HasIndex(pl => new { pl.ProviderId, pl.PracticeLocationId }).IsUnique();
        builder.HasOne<PracticeLocation>()
            .WithMany()
            .HasForeignKey(pl => pl.PracticeLocationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
