using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.Facilities.AssetTypes.Queries.ListPaged;

public sealed class ListAssetTypesPagedQueryHandler
    : IRequestHandler<ListAssetTypesPagedQuery, PageResult<AssetTypeDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListAssetTypesPagedQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<PageResult<AssetTypeDto>> Handle(ListAssetTypesPagedQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        var query = _ctx.AssetTypes.AsNoTracking()
            .Where(t => t.TenantId == tenantId && !t.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(t => t.Name.Contains(term));
        }

        // A type without a default SLA has no value to compare, so a range filter leaves it out.
        if (request.MinSlaHours.HasValue)
            query = query.Where(t => t.DefaultSlaHours != null && t.DefaultSlaHours >= request.MinSlaHours);

        if (request.MaxSlaHours.HasValue)
            query = query.Where(t => t.DefaultSlaHours != null && t.DefaultSlaHours <= request.MaxSlaHours);

        if (request.InUse.HasValue)
        {
            query = request.InUse.Value
                ? query.Where(t => t.Assets.Any(a => !a.IsDeleted))
                : query.Where(t => !t.Assets.Any(a => !a.IsDeleted));
        }

        var projected = query
            .OrderBy(t => t.Name)
            .Select(t => new AssetTypeDto
            {
                Id = t.Id,
                Name = t.Name,
                DefaultSlaHours = t.DefaultSlaHours,
                AssetCount = t.Assets.Count(a => !a.IsDeleted)
            });

        return await PageResult<AssetTypeDto>.FromQueryableAsync(projected, request.Paging, ct);
    }
}
