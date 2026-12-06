using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.ScheduledJobs.Queries.ListRuns;

public sealed class ListJobRunsQueryHandler : IRequestHandler<ListJobRunsQuery, PageResult<JobRunDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListJobRunsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<PageResult<JobRunDto>> Handle(ListJobRunsQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        var query = _ctx.JobRuns.AsNoTracking().Where(r => r.TenantId == tenantId);

        if (request.ScheduledJobId.HasValue)
            query = query.Where(r => r.ScheduledJobId == request.ScheduledJobId);

        if (!string.IsNullOrEmpty(request.Status))
            query = query.Where(r => r.Status == request.Status);

        var rows = query
            .OrderByDescending(r => r.StartedAtUtc)
            .ThenByDescending(r => r.Id)
            .ProjectToDto();

        return await PageResult<JobRunDto>.FromQueryableAsync(rows, request.Paging, ct);
    }
}
