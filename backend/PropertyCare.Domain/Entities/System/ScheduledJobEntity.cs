using PropertyCare.Domain.Common;
using PropertyCare.Domain.Entities.Facilities;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.Domain.Entities.System;

/// <summary>A recurring job definition (e.g. periodic inspection), scheduled with a cron expression.</summary>
public sealed class ScheduledJobEntity : BaseEntity, ITenantScoped
{
    public int TenantId { get; set; }
    public TenantEntity Tenant { get; set; } = null!;

    public int JobTypeId { get; set; }
    public JobTypeEntity JobType { get; set; } = null!;

    /// <summary>Five-field cron expression (minute hour day month weekday), in the local time zone.</summary>
    public string Schedule { get; set; } = null!;

    /// <summary>The building a job works on (inspection, preventive maintenance). Null for tenant-wide jobs.</summary>
    public int? BuildingId { get; set; }
    public BuildingEntity? Building { get; set; }

    public DateTime? LastRunAtUtc { get; set; }

    /// <summary>When the scheduler runs it next. Set from <see cref="Schedule"/> after every run.</summary>
    public DateTime? NextRunAtUtc { get; set; }

    public ICollection<JobRunEntity> Runs { get; set; } = new List<JobRunEntity>();

    public static class Constraints
    {
        public const int ScheduleMaxLength = 120;
    }
}
