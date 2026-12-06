using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Common.Export;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListForTriage;
using PropertyCare.Application.Modules.Reports;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.ExportForTriage;

public sealed class ExportTriageRequestsQueryHandler : IRequestHandler<ExportTriageRequestsQuery, ReportFile>
{
    /// <summary>Upper limit on exported rows, so one click cannot pull the whole table into memory.</summary>
    public const int MaxRows = 10_000;

    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string CsvContentType = "text/csv";

    private static readonly string[] Columns =
    [
        "ID", "Title", "Building", "Unit", "Priority", "Status", "Reported by", "Assigned to", "Created", "Description"
    ];

    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;
    private readonly ITableExportWriter _writer;
    private readonly TimeProvider _clock;

    public ExportTriageRequestsQueryHandler(
        IAppDbContext ctx, IAppCurrentUser currentUser, ITableExportWriter writer, TimeProvider clock)
    {
        _ctx = ctx;
        _currentUser = currentUser;
        _writer = writer;
        _clock = clock;
    }

    public async Task<ReportFile> Handle(ExportTriageRequestsQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        // The same filters, sorting and columns as the triage list, only without paging.
        var rows = await _ctx.MaintenanceRequests.AsNoTracking()
            .Where(r => r.TenantId == tenantId && !r.IsDeleted)
            .ApplyFilters(request)
            .ApplySort(request)
            .ProjectToDto()
            .Take(MaxRows)
            .ToListAsync(ct);

        var table = new ExportTable
        {
            Title = "Triage",
            Columns = Columns,
            Rows = rows.Select(r => new object?[]
            {
                r.Id, r.Title, r.BuildingName, r.UnitLabel, r.PriorityName, r.StatusName,
                r.CreatedByName, r.AssignedToName, r.CreatedAtUtc, r.Description
            }).ToList()
        };

        var stamp = _clock.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd");
        var isExcel = request.Format!.Equals(ExportFormats.Xlsx, StringComparison.OrdinalIgnoreCase);

        return new ReportFile
        {
            FileName = $"triage_{stamp}.{(isExcel ? ExportFormats.Xlsx : ExportFormats.Csv)}",
            ContentType = isExcel ? XlsxContentType : CsvContentType,
            Content = isExcel ? _writer.WriteXlsx(table) : _writer.WriteCsv(table)
        };
    }
}
