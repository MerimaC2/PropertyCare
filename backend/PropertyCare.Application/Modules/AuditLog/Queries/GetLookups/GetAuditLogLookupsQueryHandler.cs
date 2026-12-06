using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Modules.Lookups;

namespace PropertyCare.Application.Modules.AuditLog.Queries.GetLookups;

public sealed class GetAuditLogLookupsQueryHandler
    : IRequestHandler<GetAuditLogLookupsQuery, GetAuditLogLookupsQueryDto>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public GetAuditLogLookupsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<GetAuditLogLookupsQueryDto> Handle(GetAuditLogLookupsQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        var users = await _ctx.Users.AsNoTracking()
            .Where(u => u.TenantId == tenantId && !u.IsDeleted)
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
            .Select(u => new LookupItemDto { Id = u.Id, Name = u.FirstName + " " + u.LastName + " (" + u.Role.Name + ")" })
            .ToListAsync(ct);

        return new GetAuditLogLookupsQueryDto { Users = users };
    }
}
