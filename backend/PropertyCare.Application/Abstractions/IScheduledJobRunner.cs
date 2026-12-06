namespace PropertyCare.Application.Abstractions;

/// <summary>
/// Runs one scheduled job and records the run in the run log. Used by the background scheduler
/// and by the administrator's "Run now".
/// </summary>
public interface IScheduledJobRunner
{
    /// <summary>
    /// Runs the job now and returns the id of its run log row. A job that fails is recorded as
    /// Failed, not thrown. Throws a ConflictException when the same job is already running.
    /// </summary>
    Task<int> RunAsync(int scheduledJobId, string trigger, int? triggeredByUserId, CancellationToken ct);
}
