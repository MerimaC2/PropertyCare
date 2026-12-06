namespace PropertyCare.Application.Modules.ScheduledJobs.Queries.List;

/// <summary>The scheduled jobs of the administrator's tenant with their last and next run.</summary>
public sealed class ListScheduledJobsQuery : IRequest<List<ScheduledJobDto>>
{
}

public sealed class ScheduledJobDto
{
    public int Id { get; init; }
    public string JobTypeCode { get; init; } = null!;
    public string JobTypeName { get; init; } = null!;
    public string? BuildingName { get; init; }
    public string Schedule { get; init; } = null!;
    public DateTime? LastRunAtUtc { get; init; }
    public DateTime? NextRunAtUtc { get; init; }

    /// <summary>Running, Succeeded or Failed; null when the job never ran.</summary>
    public string? LastRunStatus { get; init; }
    public string? LastRunMessage { get; init; }
}
