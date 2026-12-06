using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Modules.ScheduledJobs.Commands.Run;
using PropertyCare.Application.Modules.ScheduledJobs.Jobs;
using PropertyCare.Application.Modules.ScheduledJobs.Queries.List;
using PropertyCare.Application.Modules.ScheduledJobs.Queries.ListRuns;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Infrastructure.Jobs;
using PropertyCare.Infrastructure.Reports;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class ScheduledJobsTests
{
    // Seeded: job types 1 Inspection, 2 Preventive maintenance, 3 Stale request reminder;
    // priorities 1 Low (72 h), 2 Medium (48 h), 3 High (24 h), 4 Critical (4 h); request status 1 New, 2 Assigned.

    // --- The jobs themselves ---

    [Fact]
    public async Task InspectionJob_FilesANewLowPriorityRequest_UnderTheFirstAdmin_AndNotifiesAdmins()
    {
        await using var ctx = TestDbContextFactory.Create();
        var admin = TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
        var building = TestData.AddBuilding(ctx, "North");
        var job = AddJob(ctx, jobTypeId: 1, buildingId: building.Id);

        var message = await new CreateScheduledRequestJob(ctx, new FakeCurrentUser()).RunAsync(job, CancellationToken.None);

        var request = await ctx.MaintenanceRequests.Include(r => r.StatusHistory).SingleAsync();
        Assert.Equal("Inspection: North", request.Title);
        Assert.Equal(building.Id, request.BuildingId);
        Assert.Equal(1, request.StatusId);   // New, so it goes through triage
        Assert.Equal(1, request.PriorityId); // Low: the longest SLA
        Assert.Equal(admin.Id, request.CreatedByUserId);
        Assert.Single(request.StatusHistory);
        Assert.True(await ctx.Notifications.AnyAsync(n => n.UserId == admin.Id && n.Title == "Scheduled request created"));
        Assert.Equal($"Created request #{request.Id} \"Inspection: North\".", message);
    }

    [Fact]
    public async Task InspectionJob_RunNow_FilesTheRequestUnderTheAdminWhoPressedIt()
    {
        await using var ctx = TestDbContextFactory.Create();
        TestData.AddUser(ctx, roleId: 1, email: "first@test.ba");
        var second = TestData.AddUser(ctx, roleId: 1, email: "second@test.ba");
        var job = AddJob(ctx, jobTypeId: 2, buildingId: TestData.AddBuilding(ctx).Id);

        await new CreateScheduledRequestJob(ctx, new FakeCurrentUser { UserId = second.Id }).RunAsync(job, CancellationToken.None);

        Assert.Equal(second.Id, (await ctx.MaintenanceRequests.SingleAsync()).CreatedByUserId);
    }

    [Fact]
    public async Task InspectionJob_WithoutABuilding_Throws()
    {
        await using var ctx = TestDbContextFactory.Create();
        TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
        var job = AddJob(ctx, jobTypeId: 1, buildingId: null);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new CreateScheduledRequestJob(ctx, new FakeCurrentUser()).RunAsync(job, CancellationToken.None));
    }

    [Fact]
    public async Task StaleReminder_CountsOnlyNewRequestsPastTheirPrioritySla()
    {
        await using var ctx = TestDbContextFactory.Create();
        var admin = TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
        var building = TestData.AddBuilding(ctx);
        var now = DateTime.UtcNow;
        var critical5h = AddRequest(ctx, building.Id, admin.Id, priorityId: 4, statusId: 1, now.AddHours(-5)); // 4 h SLA: stale
        AddRequest(ctx, building.Id, admin.Id, priorityId: 1, statusId: 1, now.AddHours(-5));                  // 72 h SLA: fine
        AddRequest(ctx, building.Id, admin.Id, priorityId: 4, statusId: 2, now.AddHours(-10));                 // already assigned
        var job = AddJob(ctx, jobTypeId: 3, buildingId: null);

        var message = await new StaleRequestsReminderJob(ctx, TimeProvider.System).RunAsync(job, CancellationToken.None);

        Assert.Equal($"1 request is still New past its SLA: #{critical5h.Id}. Notified 1 administrator(s).", message);
        var notification = await ctx.Notifications.SingleAsync();
        Assert.Equal(admin.Id, notification.UserId);
        Assert.Contains($"#{critical5h.Id}", notification.Message);
    }

    [Fact]
    public async Task StaleReminder_WithNothingStale_SendsNothing()
    {
        await using var ctx = TestDbContextFactory.Create();
        TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
        var job = AddJob(ctx, jobTypeId: 3, buildingId: null);

        var message = await new StaleRequestsReminderJob(ctx, TimeProvider.System).RunAsync(job, CancellationToken.None);

        Assert.Equal("No requests are waiting past their SLA.", message);
        Assert.False(await ctx.Notifications.AnyAsync());
    }

    // --- Runner and scheduler (real DI scopes over one in-memory database) ---

    [Fact]
    public async Task Runner_Success_RecordsTheRun_AndPlansTheNextOne()
    {
        await using var services = BuildServices();
        var jobId = Seed(services, jobTypeId: 1, withBuilding: true);

        var runId = await services.GetRequiredService<ScheduledJobRunner>()
            .RunAsync(jobId, JobRunEntity.Triggers.Manual, null, CancellationToken.None);

        await using var scope = services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var run = await ctx.JobRuns.IgnoreQueryFilters().SingleAsync(r => r.Id == runId);
        Assert.Equal(JobRunEntity.Statuses.Succeeded, run.Status);
        Assert.Equal(JobRunEntity.Triggers.Manual, run.Trigger);
        Assert.StartsWith("Created request #", run.Message);
        Assert.NotNull(run.FinishedAtUtc);

        var job = await ctx.ScheduledJobs.IgnoreQueryFilters().SingleAsync(j => j.Id == jobId);
        Assert.Equal(run.StartedAtUtc, job.LastRunAtUtc);
        Assert.True(job.NextRunAtUtc > DateTime.UtcNow);
        Assert.Equal(1, await ctx.MaintenanceRequests.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task Runner_Failure_IsRecordedAsFailed_AndSavesNothingOfTheWork()
    {
        await using var services = BuildServices();
        var jobId = Seed(services, jobTypeId: 1, withBuilding: false);

        var runId = await services.GetRequiredService<ScheduledJobRunner>()
            .RunAsync(jobId, JobRunEntity.Triggers.Schedule, null, CancellationToken.None);

        await using var scope = services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        var run = await ctx.JobRuns.IgnoreQueryFilters().SingleAsync(r => r.Id == runId);
        Assert.Equal(JobRunEntity.Statuses.Failed, run.Status);
        Assert.Contains("no building", run.Message);
        Assert.False(await ctx.MaintenanceRequests.IgnoreQueryFilters().AnyAsync());
        // A failed job is still planned again
        Assert.NotNull((await ctx.ScheduledJobs.IgnoreQueryFilters().SingleAsync()).NextRunAtUtc);
    }

    [Fact]
    public async Task Runner_SameJobAlreadyRunning_IsAConflict()
    {
        await using var services = BuildServices();
        var jobId = Seed(services, jobTypeId: 3, withBuilding: false);
        await using (var scope = services.CreateAsyncScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            ctx.JobRuns.Add(new JobRunEntity
            {
                TenantId = 1, ScheduledJobId = jobId, Trigger = JobRunEntity.Triggers.Schedule,
                Status = JobRunEntity.Statuses.Running, StartedAtUtc = DateTime.UtcNow.AddMinutes(-1)
            });
            ctx.SaveChanges();
        }

        await Assert.ThrowsAsync<ConflictException>(() => services.GetRequiredService<ScheduledJobRunner>()
            .RunAsync(jobId, JobRunEntity.Triggers.Manual, null, CancellationToken.None));
    }

    [Fact]
    public async Task SchedulerTick_PlansNewJobs_RunsDueJobs_LeavesFutureJobs()
    {
        await using var services = BuildServices();
        int unplannedId, dueId, futureId;
        await using (var scope = services.CreateAsyncScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            ctx.Database.EnsureCreated();
            TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
            unplannedId = AddJob(ctx, jobTypeId: 3, buildingId: null).Id;
            dueId = AddJob(ctx, jobTypeId: 3, buildingId: null, nextRunAtUtc: DateTime.UtcNow.AddMinutes(-5)).Id;
            futureId = AddJob(ctx, jobTypeId: 3, buildingId: null, nextRunAtUtc: DateTime.UtcNow.AddHours(5)).Id;
        }

        var scheduler = new JobSchedulerService(
            services.GetRequiredService<IServiceScopeFactory>(),
            services.GetRequiredService<ScheduledJobRunner>(),
            TimeProvider.System,
            new JobsOptions(),
            NullLogger<JobSchedulerService>.Instance);
        await scheduler.RunDueJobsAsync(CancellationToken.None);

        await using var check = services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<DatabaseContext>();
        var runs = await db.JobRuns.IgnoreQueryFilters().ToListAsync();
        var run = Assert.Single(runs);
        Assert.Equal(dueId, run.ScheduledJobId);
        Assert.Equal(JobRunEntity.Triggers.Schedule, run.Trigger);

        var jobs = await db.ScheduledJobs.IgnoreQueryFilters().ToDictionaryAsync(j => j.Id);
        Assert.True(jobs[unplannedId].NextRunAtUtc > DateTime.UtcNow); // planned, not run
        Assert.Null(jobs[unplannedId].LastRunAtUtc);
        Assert.True(jobs[dueId].NextRunAtUtc > DateTime.UtcNow);
        Assert.Null(jobs[futureId].LastRunAtUtc);
    }

    [Fact]
    public async Task Scheduler_SleepsUntilTheEarliestNextRun()
    {
        await using var services = BuildServices();
        await using (var scope = services.CreateAsyncScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            ctx.Database.EnsureCreated();
            AddJob(ctx, jobTypeId: 3, buildingId: null, nextRunAtUtc: DateTime.UtcNow.AddMinutes(50));
            AddJob(ctx, jobTypeId: 3, buildingId: null, nextRunAtUtc: DateTime.UtcNow.AddMinutes(20));
            var deleted = AddJob(ctx, jobTypeId: 3, buildingId: null, nextRunAtUtc: DateTime.UtcNow.AddMinutes(5));
            deleted.IsDeleted = true;
            ctx.SaveChanges();
        }

        var scheduler = new JobSchedulerService(
            services.GetRequiredService<IServiceScopeFactory>(),
            services.GetRequiredService<ScheduledJobRunner>(),
            TimeProvider.System,
            new JobsOptions(),
            NullLogger<JobSchedulerService>.Instance);
        var wait = await scheduler.TimeUntilNextRunAsync(CancellationToken.None);

        // The job in 20 minutes, not the deleted one in 5.
        Assert.InRange(wait, TimeSpan.FromMinutes(19), TimeSpan.FromMinutes(21));
    }

    [Theory]
    // Due in 10 minutes -> sleep 10 minutes and a second
    [InlineData(600, 601)]
    // Due in 3 hours -> capped at the 60 minute limit
    [InlineData(3 * 3600, 3600)]
    // Already overdue -> the shortest sleep, a second
    [InlineData(-300, 1)]
    public void Scheduler_WaitUntil_StaysWithinTheLimits(int dueInSeconds, int expectedSeconds)
    {
        var now = new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);

        var wait = JobSchedulerService.WaitUntil(now.AddSeconds(dueInSeconds), now, TimeSpan.FromMinutes(60));

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), wait);
    }

    [Fact]
    public void Scheduler_WaitUntil_NoPlannedJob_SleepsTheLongest()
    {
        Assert.Equal(TimeSpan.FromMinutes(60), JobSchedulerService.WaitUntil(null, DateTime.UtcNow, TimeSpan.FromMinutes(60)));
    }

    // --- Cron times ---

    [Theory]
    // Sunday 6 Dec 2026, 10:00 UTC -> Monday 06:00 Sarajevo = 05:00 UTC (winter, UTC+1)
    [InlineData("0 6 * * 1", "2026-12-06T10:00:00Z", "2026-12-07T05:00:00Z")]
    // Wednesday 1 Jul 2026 -> Monday 6 Jul 06:00 Sarajevo = 04:00 UTC (summer, UTC+2)
    [InlineData("0 6 * * 1", "2026-07-01T10:00:00Z", "2026-07-06T04:00:00Z")]
    // Daily 08:00, asked at 07:30 local -> the same day
    [InlineData("0 8 * * *", "2026-12-06T06:30:00Z", "2026-12-06T07:00:00Z")]
    public void Cron_NextRun_IsReadInLocalTime(string schedule, string fromUtc, string expectedUtc)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Sarajevo");

        var next = CronSchedule.NextAfter(schedule, DateTime.Parse(fromUtc).ToUniversalTime(), zone);

        Assert.Equal(DateTime.Parse(expectedUtc).ToUniversalTime(), next);
    }

    [Fact]
    public void Cron_InvalidExpression_GivesNoNextRun()
    {
        Assert.Null(CronSchedule.NextAfter("every monday", DateTime.UtcNow, TimeZoneInfo.Utc));
    }

    // --- Queries and the command ---

    [Fact]
    public async Task Queries_ShowTheLastRun_AndFilterTheRunLog()
    {
        await using var ctx = TestDbContextFactory.Create();
        var job = AddJob(ctx, jobTypeId: 3, buildingId: null);
        AddRun(ctx, job.Id, JobRunEntity.Statuses.Failed, "Boom", DateTime.UtcNow.AddHours(-2));
        AddRun(ctx, job.Id, JobRunEntity.Statuses.Succeeded, "All good", DateTime.UtcNow.AddHours(-1));
        var user = new FakeCurrentUser { UserId = 1, TenantId = 1 };

        var jobs = await new ListScheduledJobsQueryHandler(ctx, user).Handle(new ListScheduledJobsQuery(), CancellationToken.None);
        var dto = Assert.Single(jobs);
        Assert.Equal("Stale request reminder", dto.JobTypeName);
        Assert.Equal(JobRunEntity.Statuses.Succeeded, dto.LastRunStatus);
        Assert.Equal("All good", dto.LastRunMessage);

        var failed = await new ListJobRunsQueryHandler(ctx, user).Handle(
            new ListJobRunsQuery { Status = JobRunEntity.Statuses.Failed }, CancellationToken.None);
        Assert.Equal("Boom", Assert.Single(failed.Items).Message);

        // Another tenant sees none of it
        var other = await new ListScheduledJobsQueryHandler(ctx, new FakeCurrentUser { UserId = 9, TenantId = 2 })
            .Handle(new ListScheduledJobsQuery(), CancellationToken.None);
        Assert.Empty(other);
    }

    [Fact]
    public async Task RunNow_JobOfAnotherTenant_IsNotFound_AndNeverReachesTheRunner()
    {
        await using var ctx = TestDbContextFactory.Create();
        var job = AddJob(ctx, jobTypeId: 3, buildingId: null);
        var runner = new CountingRunner();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            new RunScheduledJobCommandHandler(ctx, new FakeCurrentUser { UserId = 9, TenantId = 2 }, runner)
                .Handle(new RunScheduledJobCommand { Id = job.Id }, CancellationToken.None));
        Assert.Equal(0, runner.Calls);
    }

    [Theory]
    [InlineData("Paused", false)]
    [InlineData("Failed", true)]
    [InlineData(null, true)]
    public void RunsValidator_AcceptsOnlyKnownStatuses(string? status, bool valid)
    {
        Assert.Equal(valid, new ListJobRunsQueryValidator().Validate(new ListJobRunsQuery { Status = status }).IsValid);
    }

    // --- Helpers ---

    private static ServiceProvider BuildServices()
    {
        var databaseName = TestDbContextFactory.NewDatabaseName();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<JobExecutionContext>();
        // Like the API's current user: no user in a job, the tenant from the job context.
        services.AddScoped<IAppCurrentUser>(sp => new FakeCurrentUser
        {
            TenantId = sp.GetRequiredService<JobExecutionContext>().TenantId
        });
        services.AddDbContext<DatabaseContext>(o => o.UseInMemoryDatabase(databaseName));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<DatabaseContext>());
        services.AddScoped<IScheduledJob, CreateScheduledRequestJob>();
        services.AddScoped<IScheduledJob, StaleRequestsReminderJob>();
        services.AddSingleton(new JobsOptions());
        services.AddSingleton(new ReportOptions());
        services.AddSingleton<ScheduledJobRunner>();
        return services.BuildServiceProvider();
    }

    private static int Seed(ServiceProvider services, int jobTypeId, bool withBuilding)
    {
        using var scope = services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
        ctx.Database.EnsureCreated();
        TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
        int? buildingId = withBuilding ? TestData.AddBuilding(ctx).Id : null;
        return AddJob(ctx, jobTypeId, buildingId).Id;
    }

    private static ScheduledJobEntity AddJob(DatabaseContext ctx, int jobTypeId, int? buildingId, DateTime? nextRunAtUtc = null)
    {
        var job = new ScheduledJobEntity
        {
            TenantId = 1,
            JobTypeId = jobTypeId,
            BuildingId = buildingId,
            Schedule = "0 6 * * 1",
            NextRunAtUtc = nextRunAtUtc
        };
        ctx.ScheduledJobs.Add(job);
        ctx.SaveChanges();
        ctx.Entry(job).Reference(j => j.JobType).Load();
        ctx.Entry(job).Reference(j => j.Building).Load();
        return job;
    }

    private static MaintenanceRequestEntity AddRequest(
        DatabaseContext ctx, int buildingId, int userId, int priorityId, int statusId, DateTime createdAtUtc)
    {
        var request = new MaintenanceRequestEntity
        {
            TenantId = 1, BuildingId = buildingId, CreatedByUserId = userId, PriorityId = priorityId,
            StatusId = statusId, Title = "Request", Description = "Test", CreatedAtUtc = createdAtUtc
        };
        ctx.MaintenanceRequests.Add(request);
        ctx.SaveChanges();
        return request;
    }

    private static void AddRun(DatabaseContext ctx, int jobId, string status, string message, DateTime startedAtUtc)
    {
        ctx.JobRuns.Add(new JobRunEntity
        {
            TenantId = 1, ScheduledJobId = jobId, Trigger = JobRunEntity.Triggers.Schedule,
            Status = status, Message = message, StartedAtUtc = startedAtUtc, FinishedAtUtc = startedAtUtc.AddSeconds(1)
        });
        ctx.SaveChanges();
    }

    private sealed class CountingRunner : IScheduledJobRunner
    {
        public int Calls { get; private set; }

        public Task<int> RunAsync(int scheduledJobId, string trigger, int? triggeredByUserId, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(0);
        }
    }
}
