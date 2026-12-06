using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyCare.Application.Common;
using PropertyCare.Application.Modules.Interventions;
using PropertyCare.Application.Modules.Interventions.Commands.AddWorkLog;
using PropertyCare.Application.Modules.Interventions.Queries.ListMine;
using PropertyCare.Application.Modules.WorkOrders.Commands.ChangeStatus;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.API.Controllers;

[ApiController]
[Route("api/interventions")]
[Authorize(Roles = UserRoleEntity.Names.Technician)]
public sealed class InterventionsController(ISender sender) : ControllerBase
{
    /// <summary>The current technician's work orders with their logged work, paged and filtered.</summary>
    [HttpGet]
    public async Task<PageResult<InterventionDto>> ListMine(
        [FromQuery] ListMyInterventionsQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    /// <summary>Logs work (note + minutes spent) on one of the technician's work orders.</summary>
    [HttpPost("{workOrderId:int}/logs")]
    public async Task<ActionResult<int>> AddLog(
        int workOrderId, [FromBody] AddWorkLogCommand command, CancellationToken ct)
    {
        command.WorkOrderId = workOrderId;
        return Ok(await sender.Send(command, ct));
    }

    /// <summary>Moves one of the technician's work orders to the next status.</summary>
    [HttpPatch("{workOrderId:int}/status")]
    public async Task<ActionResult<int>> ChangeStatus(
        int workOrderId, [FromBody] ChangeWorkOrderStatusCommand command, CancellationToken ct)
    {
        command.WorkOrderId = workOrderId;
        return Ok(await sender.Send(command, ct));
    }
}
