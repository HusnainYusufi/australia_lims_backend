using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PracticePlatform.Domain.Auditing;

namespace PracticePlatform.Infrastructure.Persistence.Configurations;

/// <summary>
/// The audit store lives in its own schema, logically separated from
/// operational data (NFR-AUD-01). A database trigger (added in the initial
/// migration) rejects UPDATE/DELETE so rows are immutable to all application
/// users including tenant administrators (NFR-AUD-05).
/// </summary>
internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("audit_events", "audit");
        builder.Property(e => e.Action).HasMaxLength(32);
        builder.Property(e => e.EntityType).HasMaxLength(128);
        builder.Property(e => e.EntityId).HasMaxLength(128);
        builder.Property(e => e.PayloadJson).HasColumnType("jsonb");
        builder.Property(e => e.SourceIp).HasMaxLength(64);
        builder.Property(e => e.CorrelationId).HasMaxLength(64);
        builder.Property(e => e.PreviousHash).HasMaxLength(64);
        builder.Property(e => e.Hash).HasMaxLength(64);

        builder.HasIndex(e => new { e.TenantId, e.Id });
        builder.HasIndex(e => new { e.EntityType, e.EntityId });
    }
}
