using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Modules.ScheduledJobs.Queries.ListRuns;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.ScheduledJobs.Commands.Run;

/// <summary>"Run now": runs a scheduled job immediately, outside its schedule, and returns the run.</summary>
public sealed class RunScheduledJobCommand : IRequest<JobRunDto>
{
    public int Id { get; set; }
}

public sealed class RunScheduledJobCommandHandler : IRequestHandler<RunScheduledJobCommand, JobRunDto>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;
    private readonly IScheduledJobRunner _runner;

    public RunScheduledJobCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser, IScheduledJobRunner runner)
    {
        _ctx = ctx;
        _currentUser = currentUser;
        _runner = runner;
    }

    public async Task<JobRunDto> Handle(RunScheduledJobCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("User is not authenticated.");
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        // The runner itself looks past the tenant filter (the scheduler has no user), so the
        // tenant check has to happen here, before it is called.
        var exists = await _ctx.ScheduledJobs
            .AnyAsync(j => j.Id == request.Id && j.TenantId == tenantId && !j.IsDeleted, ct);
        if (!exists)
            throw new NotFoundException("Scheduled job not found.");

        var runId = await _runner.RunAsync(request.Id, JobRunEntity.Triggers.Manual, userId, ct);

        return await _ctx.JobRuns.AsNoTracking()
            .Where(r => r.Id == runId)
            .ProjectToDto()
            .SingleAsync(ct);
    }
}
