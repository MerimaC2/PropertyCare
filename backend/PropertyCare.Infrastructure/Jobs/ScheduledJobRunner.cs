using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Modules.ScheduledJobs.Jobs;
using PropertyCare.Domain.Entities.System;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Infrastructure.Reports;

namespace PropertyCare.Infrastructure.Jobs;

/// <summary>
/// Runs one scheduled job: opens a run log row, does the work, closes the row with the result and
/// plans the next run. The work gets its own DI scope (and so its own DbContext): when it fails half
/// way, whatever it had added is thrown away with that scope instead of being saved with the log.
/// </summary>
public sealed class ScheduledJobRunner : IScheduledJobRunner
{
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _clock;
    private readonly JobsOptions _options;
    private readonly TimeZoneInfo _zone;
    private readonly ILogger<ScheduledJobRunner> _logger;

    public ScheduledJobRunner(
        IServiceScopeFactory scopes,
        TimeProvider clock,
        JobsOptions options,
        ReportOptions reportOptions,
        ILogger<ScheduledJobRunner> logger)
    {
        _scopes = scopes;
        _clock = clock;
        _options = options;
        // The same local zone the reports print in.
        _zone = TimeZoneInfo.FindSystemTimeZoneById(reportOptions.TimeZone);
        _logger = logger;
    }

    /// <summary>The next run of a schedule after the given moment, in the configured zone.</summary>
    public DateTime? NextRun(string schedule, DateTime fromUtc) => CronSchedule.NextAfter(schedule, fromUtc, _zone);

    public async Task<int> RunAsync(int scheduledJobId, string trigger, int? triggeredByUserId, CancellationToken ct)
    {
        await using var logScope = _scopes.CreateAsyncScope();
        var ctx = logScope.ServiceProvider.GetRequiredService<DatabaseContext>();

        // The scheduler has no signed-in user, so the job is read past the tenant filter; the caller
        // of "Run now" has already checked that the job is in the admin's tenant.
        var job = await ctx.ScheduledJobs.IgnoreQueryFilters()
            .Include(j => j.JobType)
            .FirstOrDefaultAsync(j => j.Id == scheduledJobId && !j.IsDeleted, ct)
            ?? throw new NotFoundException("Scheduled job not found.");
        logScope.ServiceProvider.GetRequiredService<JobExecutionContext>().TenantId = job.TenantId;

        // 1. Open the run, unless the same job is running right now (scheduler and "Run now" at once).
        var startedAtUtc = Now();
        var aliveSince = startedAtUtc.AddMinutes(-_options.StuckAfterMinutes);
        var alreadyRunning = await ctx.JobRuns.IgnoreQueryFilters().AnyAsync(
            r => r.ScheduledJobId == job.Id
                && r.Status == JobRunEntity.Statuses.Running
                && r.StartedAtUtc > aliveSince,
            ct);
        if (alreadyRunning)
            throw new ConflictException("This job is already running.");

        var run = new JobRunEntity
        {
            TenantId = job.TenantId,
            ScheduledJobId = job.Id,
            Trigger = trigger,
            TriggeredByUserId = triggeredByUserId,
            StartedAtUtc = startedAtUtc,
            Status = JobRunEntity.Statuses.Running
        };
        ctx.JobRuns.Add(run);
        await ctx.SaveChangesAsync(ct);

        // 2. The work. A failure is the result of this run, not an error of the caller.
        string message;
        try
        {
            message = await DoWorkAsync(job.Id, job.TenantId, job.JobType.Abrv, ct);
            run.Status = JobRunEntity.Statuses.Succeeded;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Scheduled job {JobId} ({JobType}) failed.", job.Id, job.JobType.Abrv);
            message = ex.Message;
            run.Status = JobRunEntity.Statuses.Failed;
        }

        // 3. Close the run and plan the next one, from now: a job that was missed while the app was
        // down runs once on start-up, not once for every missed slot.
        var finishedAtUtc = Now();
        run.FinishedAtUtc = finishedAtUtc;
        run.Message = message.Length > JobRunEntity.Constraints.MessageMaxLength
            ? message[..JobRunEntity.Constraints.MessageMaxLength]
            : message;
        job.LastRunAtUtc = startedAtUtc;
        job.NextRunAtUtc = NextRun(job.Schedule, finishedAtUtc);
        await ctx.SaveChangesAsync(CancellationToken.None);

        _logger.LogInformation("Scheduled job {JobId} ({JobType}) {Status}: {Message}",
            job.Id, job.JobType.Abrv, run.Status, run.Message);

        return run.Id;
    }

    private async Task<string> DoWorkAsync(int jobId, int tenantId, string jobTypeCode, CancellationToken ct)
    {
        await using var workScope = _scopes.CreateAsyncScope();
        workScope.ServiceProvider.GetRequiredService<JobExecutionContext>().TenantId = tenantId;

        var work = workScope.ServiceProvider.GetServices<IScheduledJob>()
            .FirstOrDefault(j => j.JobTypeCodes.Contains(jobTypeCode))
            ?? throw new InvalidOperationException($"No job is registered for the job type {jobTypeCode}.");

        var ctx = workScope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var job = await ctx.ScheduledJobs
            .Include(j => j.JobType)
            .Include(j => j.Building)
            .SingleAsync(j => j.Id == jobId, ct);

        return await work.RunAsync(job, ct);
    }

    private DateTime Now() => _clock.GetUtcNow().UtcDateTime;
}
