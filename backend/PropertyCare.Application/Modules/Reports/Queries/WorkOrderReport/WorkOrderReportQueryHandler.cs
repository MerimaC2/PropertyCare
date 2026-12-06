using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.Application.Modules.Reports.Queries.WorkOrderReport;

public sealed class WorkOrderReportQueryHandler : IRequestHandler<WorkOrderReportQuery, ReportFile>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;
    private readonly IReportPdfRenderer _renderer;
    private readonly TimeProvider _clock;

    public WorkOrderReportQueryHandler(
        IAppDbContext ctx, IAppCurrentUser currentUser, IReportPdfRenderer renderer, TimeProvider clock)
    {
        _ctx = ctx;
        _currentUser = currentUser;
        _renderer = renderer;
        _clock = clock;
    }

    public async Task<ReportFile> Handle(WorkOrderReportQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("User is not authenticated.");

        var query = _ctx.WorkOrders.AsNoTracking()
            .Where(w => w.Id == request.Id && !w.IsDeleted);

        // Administrator: any work order of the tenant (the tenant filter does that part).
        // Technician: only their own. Someone else's looks like it does not exist, as on the request details.
        if (_currentUser.Role != UserRoleEntity.Names.Administrator)
            query = query.Where(w => w.AssignedToUserId == userId);

        var generatedAtUtc = _clock.GetUtcNow().UtcDateTime;

        var data = await query
            .Select(w => new WorkOrderReportData
            {
                TenantName = w.Tenant.Name,
                WorkOrderId = w.Id,
                StatusName = w.Status.Name,
                TechnicianName = w.AssignedToUser.FirstName + " " + w.AssignedToUser.LastName,
                AssignmentNote = w.Note,
                CreatedAtUtc = w.CreatedAtUtc,
                RequestId = w.RequestId,
                RequestTitle = w.Request.Title,
                RequestDescription = w.Request.Description,
                PriorityName = w.Request.Priority.Name,
                ReportedBy = w.Request.CreatedByUser.FirstName + " " + w.Request.CreatedByUser.LastName,
                BuildingName = w.Request.Building.Name,
                BuildingAddress = w.Request.Building.Address,
                UnitLabel = w.Request.Unit != null ? w.Request.Unit.Label : null,
                AssetName = w.Request.Asset != null ? w.Request.Asset.Name : null,
                TotalMinutes = w.WorkLogs.Where(l => !l.IsDeleted).Sum(l => l.MinutesSpent),
                Logs = w.WorkLogs
                    .Where(l => !l.IsDeleted)
                    .OrderBy(l => l.CreatedAtUtc)
                    .Select(l => new WorkOrderReportLog
                    {
                        CreatedAtUtc = l.CreatedAtUtc,
                        Note = l.Note,
                        MinutesSpent = l.MinutesSpent
                    })
                    .ToList(),
                GeneratedAtUtc = generatedAtUtc
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Work order not found.");

        return new ReportFile
        {
            FileName = $"work-order-{data.WorkOrderId}.pdf",
            Content = _renderer.RenderWorkOrder(data)
        };
    }
}
