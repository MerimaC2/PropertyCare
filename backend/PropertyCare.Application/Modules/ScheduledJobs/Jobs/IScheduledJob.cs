using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.ScheduledJobs.Jobs;

/// <summary>
/// The work behind one or more job types. The runner picks the class by the job type code, so a new
/// kind of job is one new class plus a job type row.
/// </summary>
public interface IScheduledJob
{
    /// <summary>The job type codes (<see cref="JobTypeEntity.Codes"/>) this class runs.</summary>
    IReadOnlyCollection<string> JobTypeCodes { get; }

    /// <summary>
    /// Does the work for the given job (loaded with its job type and building) and returns a short
    /// summary for the run log. Throws when the job cannot do its work; the runner records that as Failed.
    /// </summary>
    Task<string> RunAsync(ScheduledJobEntity job, CancellationToken ct);
}
