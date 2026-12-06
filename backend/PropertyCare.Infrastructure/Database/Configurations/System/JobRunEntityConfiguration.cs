using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Infrastructure.Database.Configurations.System;

public class JobRunEntityConfiguration : IEntityTypeConfiguration<JobRunEntity>
{
    public void Configure(EntityTypeBuilder<JobRunEntity> builder)
    {
        builder.ToTable("JobRuns");

        builder.Property(x => x.Trigger)
            .IsRequired()
            .HasMaxLength(JobRunEntity.Constraints.TriggerMaxLength);

        builder.Property(x => x.Status)
            .IsRequired()
            .HasMaxLength(JobRunEntity.Constraints.StatusMaxLength);

        builder.Property(x => x.Message)
            .HasMaxLength(JobRunEntity.Constraints.MessageMaxLength);

        // The run log is read newest first, per job.
        builder.HasIndex(x => new { x.ScheduledJobId, x.StartedAtUtc });

        builder.HasOne(x => x.Tenant)
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ScheduledJob)
            .WithMany(x => x.Runs)
            .HasForeignKey(x => x.ScheduledJobId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.TriggeredByUser)
            .WithMany()
            .HasForeignKey(x => x.TriggeredByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
