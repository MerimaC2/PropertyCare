using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.Facilities.Assets.Queries.List;

public sealed class ListAssetsQueryHandler : IRequestHandler<ListAssetsQuery, PageResult<AssetDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListAssetsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<PageResult<AssetDto>> Handle(ListAssetsQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        var query = _ctx.Assets.AsNoTracking()
            .Where(a => a.TenantId == tenantId && !a.IsDeleted && !a.Unit.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(a => a.Name.Contains(term));
        }

        if (request.BuildingId.HasValue)
            query = query.Where(a => a.Unit.BuildingId == request.BuildingId);

        if (request.UnitId.HasValue)
            query = query.Where(a => a.UnitId == request.UnitId);

        if (request.AssetTypeId.HasValue)
            query = query.Where(a => a.AssetTypeId == request.AssetTypeId);

        // A request is open until it reaches a terminal status (completed or cancelled).
        var openRequests = _ctx.MaintenanceRequests.Where(r => !r.IsDeleted && !r.Status.IsTerminal);

        if (request.HasOpenRequests.HasValue)
        {
            query = request.HasOpenRequests.Value
                ? query.Where(a => openRequests.Any(r => r.AssetId == a.Id))
                : query.Where(a => !openRequests.Any(r => r.AssetId == a.Id));
        }

        var projected = query
            .OrderBy(a => a.Unit.Building.Name)
            .ThenBy(a => a.Unit.Label)
            .ThenBy(a => a.Name)
            .Select(a => new AssetDto
            {
                Id = a.Id,
                UnitId = a.UnitId,
                UnitLabel = a.Unit.Label,
                BuildingId = a.Unit.BuildingId,
                BuildingName = a.Unit.Building.Name,
                Name = a.Name,
                AssetTypeId = a.AssetTypeId,
                AssetTypeName = a.AssetType.Name,
                OpenRequestCount = openRequests.Count(r => r.AssetId == a.Id)
            });

        return await PageResult<AssetDto>.FromQueryableAsync(projected, request.Paging, ct);
    }
}
