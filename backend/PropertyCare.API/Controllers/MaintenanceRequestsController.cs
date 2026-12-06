using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyCare.API.Models;
using PropertyCare.Application.Common;
using PropertyCare.Application.Modules.MaintenanceRequests;
using PropertyCare.Application.Modules.MaintenanceRequests.Commands.AddComment;
using PropertyCare.Application.Modules.MaintenanceRequests.Commands.Create;
using PropertyCare.Application.Modules.MaintenanceRequests.Commands.UploadImage;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ExportForTriage;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.GetDetails;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.GetImageContent;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListForTriage;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListComments;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListImages;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListMy;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.API.Controllers;

[ApiController]
[Route("api/maintenance-requests")]
public sealed class MaintenanceRequestsController(ISender sender) : ControllerBase
{
    /// <summary>Creates a new fault report (reporter only).</summary>
    [HttpPost]
    [Authorize(Roles = UserRoleEntity.Names.Reporter)]
    public async Task<ActionResult<int>> Create(
        [FromBody] CreateMaintenanceRequestCommand command,
        CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return Ok(id);
    }

    /// <summary>Paged list of the current reporter's own requests with filters.</summary>
    [HttpGet("my")]
    [Authorize(Roles = UserRoleEntity.Names.Reporter)]
    public async Task<PageResult<ListMyMaintenanceRequestsQueryDto>> ListMy(
        [FromQuery] ListMyMaintenanceRequestsQuery query,
        CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    /// <summary>Paged, filterable and sortable list of all requests for admin triage.</summary>
    [HttpGet("triage")]
    [Authorize(Roles = UserRoleEntity.Names.Administrator)]
    public async Task<PageResult<ListTriageRequestsQueryDto>> ListForTriage(
        [FromQuery] ListTriageRequestsQuery query,
        CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    /// <summary>
    /// The triage list as a CSV or Excel file (format=csv|xlsx), with the same filters and sorting
    /// as the list above but without paging.
    /// </summary>
    [HttpGet("triage/export")]
    [Authorize(Roles = UserRoleEntity.Names.Administrator)]
    public async Task<IActionResult> ExportTriage(
        [FromQuery] ExportTriageRequestsQuery query,
        CancellationToken ct)
    {
        var file = await sender.Send(query, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>
    /// Full details of one request. The handler authorizes per role: the reporter who created it,
    /// an administrator of its tenant, or the technician assigned to its work order.
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<RequestDetailsDto> GetDetails(int id, CancellationToken ct)
    {
        return await sender.Send(new GetRequestDetailsQuery { Id = id }, ct);
    }

    /// <summary>Comments on a request, oldest first (same access rule as the details).</summary>
    [HttpGet("{id:int}/comments")]
    [Authorize]
    public async Task<IReadOnlyList<RequestCommentDto>> ListComments(int id, CancellationToken ct)
    {
        return await sender.Send(new ListRequestCommentsQuery { RequestId = id }, ct);
    }

    /// <summary>Adds a comment to a request the current user may see.</summary>
    [HttpPost("{id:int}/comments")]
    [Authorize]
    public async Task<RequestCommentDto> AddComment(
        int id, [FromBody] AddRequestCommentCommand command, CancellationToken ct)
    {
        command.RequestId = id;
        return await sender.Send(command, ct);
    }

    /// <summary>Attaches a photo to one of the reporter's own requests (multipart upload).</summary>
    [HttpPost("{id:int}/images")]
    [Authorize(Roles = UserRoleEntity.Names.Reporter)]
    public async Task<ActionResult<RequestImageDto>> UploadImage(
        int id,
        IFormFile file,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ErrorDto { Code = "validation.error", Message = "A file is required." });

        await using var content = file.OpenReadStream();
        var dto = await sender.Send(new UploadRequestImageCommand
        {
            RequestId = id,
            FileName = file.FileName,
            ContentType = file.ContentType,
            SizeBytes = file.Length,
            Content = content
        }, ct);

        return Ok(dto);
    }

    /// <summary>
    /// Lists the photos attached to a request. The handler authorizes per role: the reporter who
    /// created it, an administrator of its tenant, or the technician assigned to its work order.
    /// </summary>
    [HttpGet("{id:int}/images")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<RequestImageDto>>> ListImages(
        int id,
        CancellationToken ct)
    {
        return Ok(await sender.Send(new ListRequestImagesQuery { RequestId = id }, ct));
    }

    /// <summary>
    /// Streams one attachment. Attachments live outside the web root, so this action is the only
    /// way to read them and it re-checks access rights on the file itself.
    /// </summary>
    [HttpGet("{id:int}/images/{imageId:int}/content")]
    [Authorize]
    public async Task<IActionResult> GetImageContent(
        int id,
        int imageId,
        CancellationToken ct)
    {
        var image = await sender.Send(
            new GetRequestImageContentQuery { RequestId = id, ImageId = imageId }, ct);

        return File(image.Content, image.ContentType, image.FileName);
    }
}
