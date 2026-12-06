using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.ScheduledJobs.Queries.List;

public sealed class ListScheduledJobsQueryHandler : IRequestHandler<ListScheduledJobsQuery, List<ScheduledJobDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListScheduledJobsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<List<ScheduledJobDto>> Handle(ListScheduledJobsQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        return await _ctx.ScheduledJobs.AsNoTracking()
            .Where(j => j.TenantId == tenantId && !j.IsDeleted)
            .OrderBy(j => j.JobType.Name).ThenBy(j => j.Id)
            .Select(j => new ScheduledJobDto
            {
                Id = j.Id,
                JobTypeCode = j.JobType.Abrv,
                JobTypeName = j.JobType.Name,
                BuildingName = j.Building != null ? j.Building.Name : null,
                Schedule = j.Schedule,
                LastRunAtUtc = j.LastRunAtUtc,
                NextRunAtUtc = j.NextRunAtUtc,
                LastRunStatus = j.Runs
                    .OrderByDescending(r => r.StartedAtUtc).ThenByDescending(r => r.Id)
                    .Select(r => r.Status)
                    .FirstOrDefault(),
                LastRunMessage = j.Runs
                    .OrderByDescending(r => r.StartedAtUtc).ThenByDescending(r => r.Id)
                    .Select(r => r.Message)
                    .FirstOrDefault()
            })
            .ToListAsync(ct);
    }
}
