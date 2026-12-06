using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.System;
using PropertyCare.Infrastructure.Database;

namespace PropertyCare.Infrastructure.Jobs;

/// <summary>
/// The background scheduler: every few seconds it looks for jobs whose next run has come and runs
/// them, one after another. It is a hosted service, so it starts and stops with the API.
/// </summary>
public sealed class JobSchedulerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ScheduledJobRunner _runner;
    private readonly TimeProvider _clock;
    private readonly JobsOptions _options;
    private readonly ILogger<JobSchedulerService> _logger;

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

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, _options.PollSeconds)));
        try
        {
            do
            {
                try
                {
                    await RunDueJobsAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // A broken tick (database down, say) must not end the scheduler for good.
                    _logger.LogError(ex, "The job scheduler tick failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // The API is stopping.
        }
    }

    /// <summary>One tick: plan jobs that have no next run yet, then run the ones that are due.</summary>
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
