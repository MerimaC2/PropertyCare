using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListForTriage;

public sealed class ListTriageRequestsQueryHandler
    : IRequestHandler<ListTriageRequestsQuery, PageResult<ListTriageRequestsQueryDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListTriageRequestsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<PageResult<ListTriageRequestsQueryDto>> Handle(
        ListTriageRequestsQuery request,
        CancellationToken ct)
    {
        // This list had no tenant restriction at all, so triage showed every tenant's requests.
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        // Filters, sorting and the row shape are shared with the triage export (TriageRequestQuery).
        var projected = _ctx.MaintenanceRequests.AsNoTracking()
            .Where(r => r.TenantId == tenantId && !r.IsDeleted)
            .ApplyFilters(request)
            .ApplySort(request)
            .ProjectToDto();

        return await PageResult<ListTriageRequestsQueryDto>
            .FromQueryableAsync(projected, request.Paging, ct);
    }
}
