using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.Facilities.Units.Queries.List;

public sealed class ListUnitsQueryHandler : IRequestHandler<ListUnitsQuery, PageResult<UnitDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListUnitsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<PageResult<UnitDto>> Handle(ListUnitsQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        var query = _ctx.Units.AsNoTracking()
            .Where(u => u.TenantId == tenantId && !u.IsDeleted && !u.Building.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(u => u.Label.Contains(term) || u.Building.Name.Contains(term));
        }

        if (request.BuildingId.HasValue)
            query = query.Where(u => u.BuildingId == request.BuildingId);

        if (request.MinAssetCount.HasValue)
            query = query.Where(u => u.Assets.Count(a => !a.IsDeleted) >= request.MinAssetCount);

        if (request.MaxAssetCount.HasValue)
            query = query.Where(u => u.Assets.Count(a => !a.IsDeleted) <= request.MaxAssetCount);

        // A request is open until it reaches a terminal status (completed or cancelled).
        var openRequests = _ctx.MaintenanceRequests.Where(r => !r.IsDeleted && !r.Status.IsTerminal);

        if (request.HasOpenRequests.HasValue)
        {
            query = request.HasOpenRequests.Value
                ? query.Where(u => openRequests.Any(r => r.UnitId == u.Id))
                : query.Where(u => !openRequests.Any(r => r.UnitId == u.Id));
        }

        var projected = query
            .OrderBy(u => u.Building.Name)
            .ThenBy(u => u.Label)
            .Select(u => new UnitDto
            {
                Id = u.Id,
                BuildingId = u.BuildingId,
                BuildingName = u.Building.Name,
                Label = u.Label,
                AssetCount = u.Assets.Count(a => !a.IsDeleted),
                OpenRequestCount = openRequests.Count(r => r.UnitId == u.Id)
            });

        return await PageResult<UnitDto>.FromQueryableAsync(projected, request.Paging, ct);
    }
}
