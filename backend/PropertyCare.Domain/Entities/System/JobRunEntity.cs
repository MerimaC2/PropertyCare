using PropertyCare.Domain.Common;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.Domain.Entities.System;

/// <summary>One run of a scheduled job: when, why, how it ended and what it did.</summary>
public sealed class JobRunEntity : BaseEntity, ITenantScoped
{
    public int TenantId { get; set; }
    public TenantEntity Tenant { get; set; } = null!;

    public int ScheduledJobId { get; set; }
    public ScheduledJobEntity ScheduledJob { get; set; } = null!;

    /// <summary>One of <see cref="Triggers"/>.</summary>
    public string Trigger { get; set; } = null!;

    /// <summary>The administrator who pressed "Run now". Null for scheduled runs.</summary>
    public int? TriggeredByUserId { get; set; }
    public AppUserEntity? TriggeredByUser { get; set; }

    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }

    /// <summary>One of <see cref="Statuses"/>.</summary>
    public string Status { get; set; } = null!;

    /// <summary>What the run did ("Created request #21") or why it failed.</summary>
    public string? Message { get; set; }

    public static class Triggers
    {
        public const string Schedule = "Schedule";
        public const string Manual = "Manual";
    }

    public static class Statuses
    {
        public const string Running = "Running";
        public const string Succeeded = "Succeeded";
        public const string Failed = "Failed";

        public static readonly string[] All = [Running, Succeeded, Failed];
    }

    public static class Constraints
    {
        public const int TriggerMaxLength = 20;
        public const int StatusMaxLength = 20;
        public const int MessageMaxLength = 1000;
    }
}
