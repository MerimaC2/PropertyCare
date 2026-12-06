using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.System;
using PropertyCare.Infrastructure.Database;

namespace PropertyCare.Infrastructure.Jobs;

/// <summary>
/// The background scheduler: it runs the jobs whose next run has come, one after another, and then
/// sleeps until the next job is due (at most <see cref="JobsOptions.MaxWaitMinutes"/>). So a job runs
/// on time and the database is only asked when there is something to do. It is a hosted service,
/// so it starts and stops with the API.
/// </summary>
public sealed class JobSchedulerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ScheduledJobRunner _runner;
    private readonly TimeProvider _clock;
    private readonly JobsOptions _options;
    private readonly ILogger<JobSchedulerService> _logger;

    /// <summary>Shortest sleep, so a job that is due again at once can't make the loop spin.</summary>
    private static readonly TimeSpan MinWait = TimeSpan.FromSeconds(1);

    /// <summary>After a failed check (database down, say) try again in a minute.</summary>
    private static readonly TimeSpan RetryAfterError = TimeSpan.FromMinutes(1);

    public JobSchedulerService(
        IServiceScopeFactory scopes,
        ScheduledJobRunner runner,
        TimeProvider clock,
        JobsOptions options,
        ILogger<JobSchedulerService> logger)
    {
        _scopes = scopes;
        _runner = runner;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("The job scheduler is turned off (Jobs:Enabled).");
            return;
        }

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                TimeSpan wait;
                try
                {
                    await RunDueJobsAsync(stoppingToken);
                    wait = await TimeUntilNextRunAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // A broken check must not end the scheduler for good.
                    _logger.LogError(ex, "The job scheduler check failed.");
                    wait = RetryAfterError;
                }

                _logger.LogInformation(
                    "Next job check at {NextCheckUtc:u} (in {Wait}).", _clock.GetUtcNow().Add(wait), wait);
                await Task.Delay(wait, _clock, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // The API is stopping.
        }
    }

    /// <summary>How long to sleep: until the earliest next run of any job, within the limits.</summary>
    public async Task<TimeSpan> TimeUntilNextRunAsync(CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

        var earliest = await ctx.ScheduledJobs.IgnoreQueryFilters()
            .Where(j => !j.IsDeleted && j.NextRunAtUtc != null)
            .MinAsync(j => j.NextRunAtUtc, ct);

        return WaitUntil(earliest, _clock.GetUtcNow().UtcDateTime, TimeSpan.FromMinutes(Math.Max(1, _options.MaxWaitMinutes)));
    }

    /// <summary>
    /// The sleep before the next check: until <paramref name="nextRunUtc"/> plus a second (so the job
    /// is surely due when the scheduler wakes), never shorter than a second and never longer than
    /// <paramref name="maxWait"/>. No planned job at all means the longest sleep.
    /// </summary>
    public static TimeSpan WaitUntil(DateTime? nextRunUtc, DateTime nowUtc, TimeSpan maxWait)
    {
        if (nextRunUtc is null)
            return maxWait;

        var wait = nextRunUtc.Value - nowUtc + TimeSpan.FromSeconds(1);
        if (wait < MinWait)
            return MinWait;
        return wait > maxWait ? maxWait : wait;
    }

    /// <summary>One check: plan jobs that have no next run yet, then run the ones that are due.</summary>
    public async Task RunDueJobsAsync(CancellationToken ct)
    {
        var nowUtc = _clock.GetUtcNow().UtcDateTime;
        List<int> dueIds;

        await using (var scope = _scopes.CreateAsyncScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();

            // All tenants: the scheduler works for everyone, each job then runs in its own tenant.
            var jobs = await ctx.ScheduledJobs.IgnoreQueryFilters()
                .Where(j => !j.IsDeleted && (j.NextRunAtUtc == null || j.NextRunAtUtc <= nowUtc))
                .ToListAsync(ct);

            // A new job (or one from before the scheduler existed) is planned first, not run at once.
            var unplanned = jobs.Where(j => j.NextRunAtUtc == null).ToList();
            foreach (var job in unplanned)
                job.NextRunAtUtc = _runner.NextRun(job.Schedule, nowUtc);
            if (unplanned.Count > 0)
                await ctx.SaveChangesAsync(ct);

            dueIds = jobs.Except(unplanned).Select(j => j.Id).ToList();
        }

        foreach (var id in dueIds)
        {
            try
            {
                await _runner.RunAsync(id, JobRunEntity.Triggers.Schedule, null, ct);
            }
            catch (ConflictException)
            {
                // Someone pressed "Run now" on it a moment ago; that run will plan the next one.
            }
        }
    }
}
