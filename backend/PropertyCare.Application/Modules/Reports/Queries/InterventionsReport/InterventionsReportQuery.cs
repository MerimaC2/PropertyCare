namespace PropertyCare.Application.Modules.Reports.Queries.InterventionsReport;

/// <summary>Interventions (work orders) created in a date range, optionally for one building and status.</summary>
public sealed class InterventionsReportQuery : IRequest<ReportFile>
{
    /// <summary>First day, inclusive.</summary>
    public DateOnly? DateFrom { get; set; }

    /// <summary>Last day, inclusive.</summary>
    public DateOnly? DateTo { get; set; }

    public int? BuildingId { get; set; }

    /// <summary>Work order status code, e.g. COMPLETED.</summary>
    public string? StatusCode { get; set; }
}
