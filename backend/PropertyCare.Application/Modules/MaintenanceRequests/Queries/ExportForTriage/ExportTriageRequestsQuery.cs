using PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListForTriage;
using PropertyCare.Application.Modules.Reports;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.ExportForTriage;

/// <summary>
/// The triage list as a CSV or Excel file, with the same filters and sorting as on the screen
/// but without paging.
/// </summary>
public sealed class ExportTriageRequestsQuery : IRequest<ReportFile>, ITriageRequestFilters
{
    /// <summary>"csv" or "xlsx". Nullable so a missing value reaches the validator and its message.</summary>
    public string? Format { get; set; }

    public string? Search { get; set; }
    public int? StatusId { get; set; }
    public int? PriorityId { get; set; }
    public int? BuildingId { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public string? SortBy { get; set; }
    public bool SortDesc { get; set; } = true;
}
