using PropertyCare.Application.Common;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.ScheduledJobs.Queries.ListRuns;

/// <summary>The run log, newest first, optionally for one job and one result.</summary>
public sealed class ListJobRunsQuery : BasePagedQuery<JobRunDto>
{
    public int? ScheduledJobId { get; set; }

    /// <summary>Running, Succeeded or Failed.</summary>
    public string? Status { get; set; }
}

public sealed class JobRunDto
{
    public int Id { get; init; }
    public int ScheduledJobId { get; init; }
    public string JobTypeName { get; init; } = null!;
    public string? BuildingName { get; init; }
    public string Trigger { get; init; } = null!;
    public string? TriggeredByName { get; init; }
    public DateTime StartedAtUtc { get; init; }
    public DateTime? FinishedAtUtc { get; init; }
    public string Status { get; init; } = null!;
    public string? Message { get; init; }
}

public sealed class ListJobRunsQueryValidator : AbstractValidator<ListJobRunsQuery>
{
    public ListJobRunsQueryValidator()
    {
        RuleFor(x => x.Status)
            .Must(s => JobRunEntity.Statuses.All.Contains(s))
            .When(x => !string.IsNullOrEmpty(x.Status))
            .WithMessage("Unknown run status.");

        RuleFor(x => x.ScheduledJobId)
            .GreaterThan(0)
            .When(x => x.ScheduledJobId.HasValue);
    }
}

public static class JobRunQuery
{
    /// <summary>The row shape of the run log, shared by the list and by "Run now".</summary>
    public static IQueryable<JobRunDto> ProjectToDto(this IQueryable<JobRunEntity> query) =>
        query.Select(r => new JobRunDto
        {
            Id = r.Id,
            ScheduledJobId = r.ScheduledJobId,
            JobTypeName = r.ScheduledJob.JobType.Name,
            BuildingName = r.ScheduledJob.Building != null ? r.ScheduledJob.Building.Name : null,
            Trigger = r.Trigger,
            TriggeredByName = r.TriggeredByUser != null
                ? r.TriggeredByUser.FirstName + " " + r.TriggeredByUser.LastName
                : null,
            StartedAtUtc = r.StartedAtUtc,
            FinishedAtUtc = r.FinishedAtUtc,
            Status = r.Status,
            Message = r.Message
        });
}
