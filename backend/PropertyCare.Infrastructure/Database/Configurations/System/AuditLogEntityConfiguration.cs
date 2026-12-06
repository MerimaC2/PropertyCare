using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Infrastructure.Database.Configurations.System;

public class AuditLogEntityConfiguration : IEntityTypeConfiguration<AuditLogEntity>
{
    public void Configure(EntityTypeBuilder<AuditLogEntity> builder)
    {
        builder.ToTable("AuditLogs");

        builder.Property(x => x.EntityType)
            .IsRequired()
            .HasMaxLength(AuditLogEntity.Constraints.EntityTypeMaxLength);

        builder.Property(x => x.Action)
            .IsRequired()
            .HasMaxLength(AuditLogEntity.Constraints.ActionMaxLength);

        builder.Property(x => x.Changes)
            .IsRequired();

        // The screen lists newest first per tenant; the history of one record looks up by type + id.
        builder.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.EntityType, x.EntityId });

        builder.HasOne(x => x.Tenant)
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
