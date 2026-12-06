namespace PropertyCare.Application.Modules.Reports.Queries.WorkOrderReport;

/// <summary>One work order with its request, location and work logs.</summary>
public sealed class WorkOrderReportQuery : IRequest<ReportFile>
{
    public int Id { get; set; }
}
