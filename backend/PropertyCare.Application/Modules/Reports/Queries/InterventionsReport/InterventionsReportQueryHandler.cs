using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.Reports.Queries.InterventionsReport;

public sealed class InterventionsReportQueryHandler : IRequestHandler<InterventionsReportQuery, ReportFile>
{
    /// <summary>Rows printed in the table. The totals at the top always count every match.</summary>
    public const int MaxRows = 2000;

    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;
    private readonly IReportPdfRenderer _renderer;
    private readonly TimeProvider _clock;

    public InterventionsReportQueryHandler(
        IAppDbContext ctx, IAppCurrentUser currentUser, IReportPdfRenderer renderer, TimeProvider clock)
    {
        _ctx = ctx;
        _currentUser = currentUser;
        _renderer = renderer;
        _clock = clock;
    }

    public async Task<ReportFile> Handle(InterventionsReportQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        var dateFrom = request.DateFrom!.Value;
        var dateTo = request.DateTo!.Value;

        // Same day rule as the technician list: the end date is inclusive (before midnight of the next day).
        var fromUtc = dateFrom.ToDateTime(TimeOnly.MinValue);
        var toExclusiveUtc = dateTo.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var query = _ctx.WorkOrders.AsNoTracking()
            .Where(w => !w.IsDeleted && w.CreatedAtUtc >= fromUtc && w.CreatedAtUtc < toExclusiveUtc);

        var buildingFilter = "All buildings";
        if (request.BuildingId.HasValue)
        {
            // The tenant filter applies here too, so a building of another tenant is "not found".
            buildingFilter = await _ctx.Buildings.AsNoTracking()
                .Where(b => b.Id == request.BuildingId.Value && !b.IsDeleted)
                .Select(b => b.Name)
                .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("Building not found.");

            query = query.Where(w => w.Request.BuildingId == request.BuildingId.Value);
        }

        var statusFilter = "All statuses";
        if (!string.IsNullOrWhiteSpace(request.StatusCode))
        {
            statusFilter = await _ctx.WorkOrderStatuses.AsNoTracking()
                .Where(s => s.Abrv == request.StatusCode)
                .Select(s => s.Name)
                .FirstOrDefaultAsync(ct)
                ?? request.StatusCode;

            query = query.Where(w => w.Status.Abrv == request.StatusCode);
        }

        // Totals over every match, counted in SQL.
        var countByStatus = await query
            .GroupBy(w => w.Status.Name)
            .Select(g => new StatusCount { StatusName = g.Key, Count = g.Count() })
            .OrderByDescending(s => s.Count)
            .ToListAsync(ct);

        var totalMinutes = await query
            .SelectMany(w => w.WorkLogs.Where(l => !l.IsDeleted))
            .SumAsync(l => (int?)l.MinutesSpent, ct) ?? 0;

        var rows = await query
            .OrderBy(w => w.CreatedAtUtc)
            .Take(MaxRows)
            .Select(w => new InterventionsReportRow
            {
                WorkOrderId = w.Id,
                CreatedAtUtc = w.CreatedAtUtc,
                RequestTitle = w.Request.Title,
                BuildingName = w.Request.Building.Name,
                UnitLabel = w.Request.Unit != null ? w.Request.Unit.Label : null,
                TechnicianName = w.AssignedToUser.FirstName + " " + w.AssignedToUser.LastName,
                StatusName = w.Status.Name,
                TotalMinutes = w.WorkLogs.Where(l => !l.IsDeleted).Sum(l => l.MinutesSpent)
            })
            .ToListAsync(ct);

        var tenantName = await _ctx.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => t.Name)
            .FirstAsync(ct);

        var data = new InterventionsReportData
        {
            TenantName = tenantName,
            DateFrom = dateFrom,
            DateTo = dateTo,
            BuildingFilter = buildingFilter,
            StatusFilter = statusFilter,
            GeneratedAtUtc = _clock.GetUtcNow().UtcDateTime,
            TotalCount = countByStatus.Sum(s => s.Count),
            TotalMinutes = totalMinutes,
            CountByStatus = countByStatus,
            Rows = rows
        };

        return new ReportFile
        {
            FileName = $"interventions_{dateFrom:yyyy-MM-dd}_{dateTo:yyyy-MM-dd}.pdf",
            Content = _renderer.RenderInterventions(data)
        };
    }
}
