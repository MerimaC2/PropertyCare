using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyCare.Application.Common;
using PropertyCare.Application.Modules.AuditLog.Queries.GetLookups;
using PropertyCare.Application.Modules.AuditLog.Queries.List;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.API.Controllers;

/// <summary>Who changed what and when on requests and work orders. Read-only, administrators only.</summary>
[ApiController]
[Route("api/audit-log")]
[Authorize(Roles = UserRoleEntity.Names.Administrator)]
public sealed class AuditLogController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<PageResult<ListAuditLogQueryDto>> List([FromQuery] ListAuditLogQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    /// <summary>Dropdown data for the filters.</summary>
    [HttpGet("lookups")]
    public async Task<GetAuditLogLookupsQueryDto> Lookups(CancellationToken ct)
    {
        return await sender.Send(new GetAuditLogLookupsQuery(), ct);
    }
}
