using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.GetDetails;

public sealed class GetRequestDetailsQueryHandler : IRequestHandler<GetRequestDetailsQuery, RequestDetailsDto>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public GetRequestDetailsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<RequestDetailsDto> Handle(GetRequestDetailsQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("User is not authenticated.");

        // Same rule as the photo endpoints: reporter - own request, administrator - own tenant,
        // technician - requests of their work orders. Anything else looks like it does not exist.
        if (!await RequestAccess.CanViewAsync(_ctx, _currentUser, request.Id, ct))
            throw new NotFoundException("Maintenance request not found.");

        // Work log notes are for the people doing and managing the work, like the work order PDF.
        var showLogs = _currentUser.Role != UserRoleEntity.Names.Reporter;

        var details = await _ctx.MaintenanceRequests.AsNoTracking()
            .Where(r => r.Id == request.Id && !r.IsDeleted)
            .Select(r => new RequestDetailsDto
            {
                Id = r.Id,
                Title = r.Title,
                Description = r.Description,
                BuildingName = r.Building.Name,
                BuildingAddress = r.Building.Address,
                UnitLabel = r.Unit != null ? r.Unit.Label : null,
                AssetName = r.Asset != null ? r.Asset.Name : null,
                PriorityName = r.Priority.Name,
                PriorityAbrv = r.Priority.Abrv,
                StatusName = r.Status.Name,
                StatusAbrv = r.Status.Abrv,
                StatusIsTerminal = r.Status.IsTerminal,
                CreatedByName = r.CreatedByUser.FirstName + " " + r.CreatedByUser.LastName,
                CreatedAtUtc = r.CreatedAtUtc,
                WorkOrder = r.WorkOrders
                    .Where(w => !w.IsDeleted)
                    .OrderByDescending(w => w.CreatedAtUtc)
                    .Select(w => new RequestWorkOrderDto
                    {
                        Id = w.Id,
                        TechnicianName = w.AssignedToUser.FirstName + " " + w.AssignedToUser.LastName,
                        StatusName = w.Status.Name,
                        Note = w.Note,
                        TotalMinutes = w.WorkLogs.Where(l => !l.IsDeleted).Sum(l => l.MinutesSpent),
                        CreatedAtUtc = w.CreatedAtUtc,
                        IsMine = w.AssignedToUserId == userId,
                        StatusIsTerminal = w.Status.IsTerminal,
                        Logs = w.WorkLogs
                            .Where(l => showLogs && !l.IsDeleted)
                            .OrderByDescending(l => l.CreatedAtUtc)
                            .Select(l => new RequestWorkLogDto
                            {
                                Id = l.Id,
                                Note = l.Note,
                                MinutesSpent = l.MinutesSpent,
                                CreatedAtUtc = l.CreatedAtUtc
                            })
                            .ToList()
                    })
                    .FirstOrDefault(),
                History = r.StatusHistory
                    .Where(h => !h.IsDeleted)
                    .OrderBy(h => h.CreatedAtUtc)
                    .Select(h => new RequestStatusHistoryDto
                    {
                        FromStatusName = h.FromStatus != null ? h.FromStatus.Name : null,
                        ToStatusName = h.ToStatus.Name,
                        ChangedByName = h.ChangedByUser.FirstName + " " + h.ChangedByUser.LastName,
                        Note = h.Note,
                        CreatedAtUtc = h.CreatedAtUtc
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Maintenance request not found.");

        details.Comments = await RequestCommentQueries
            .ForRequest(_ctx.RequestComments.AsNoTracking(), request.Id, userId)
            .ToListAsync(ct);

        var images = await _ctx.RequestImages.AsNoTracking()
            .Where(i => i.RequestId == request.Id && !i.IsDeleted)
            .OrderBy(i => i.CreatedAtUtc)
            .Select(i => new { i.Id, i.FileName, i.ContentType, i.SizeBytes })
            .ToListAsync(ct);

        details.Images = images
            .Select(i => new RequestImageDto
            {
                Id = i.Id,
                FileName = i.FileName,
                ContentType = i.ContentType,
                SizeBytes = i.SizeBytes,
                Url = RequestImageDto.BuildContentUrl(request.Id, i.Id)
            })
            .ToList();

        return details;
    }
}
