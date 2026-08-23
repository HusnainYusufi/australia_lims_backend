using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PracticePlatform.Domain.Common;
using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Infrastructure.Persistence.Configurations;

internal static class ConfigurationExtensions
{
    /// <summary>Tenant FK + index applied to every tenant-scoped table (NFR-ARC-07).</summary>
    public static EntityTypeBuilder<TEntity> ConfigureTenantScoped<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : class, ITenantScoped
    {
        builder.HasIndex(e => e.TenantId);
        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(e => e.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        return builder;
    }
}
