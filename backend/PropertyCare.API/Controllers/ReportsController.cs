using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyCare.Application.Modules.Reports.Queries.InterventionsReport;
using PropertyCare.Application.Modules.Reports.Queries.WorkOrderReport;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.API.Controllers;

/// <summary>PDF reports, returned as file downloads.</summary>
[ApiController]
[Route("api/reports")]
public sealed class ReportsController(ISender sender) : ControllerBase
{
    /// <summary>Interventions in a date range, optionally for one building and work order status (admin).</summary>
    [HttpGet("interventions")]
    [Authorize(Roles = UserRoleEntity.Names.Administrator)]
    public async Task<IActionResult> Interventions([FromQuery] InterventionsReportQuery query, CancellationToken ct)
    {
        var file = await sender.Send(query, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>One work order. Administrators get any of their tenant, technicians only their own.</summary>
    [HttpGet("work-orders/{id:int}")]
    [Authorize(Roles = $"{UserRoleEntity.Names.Administrator},{UserRoleEntity.Names.Technician}")]
    public async Task<IActionResult> WorkOrder(int id, CancellationToken ct)
    {
        var file = await sender.Send(new WorkOrderReportQuery { Id = id }, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
