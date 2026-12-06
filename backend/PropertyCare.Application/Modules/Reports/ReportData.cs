namespace PropertyCare.Application.Modules.Reports;

/// <summary>Everything the interventions PDF shows. All times are UTC; the renderer converts them.</summary>
public sealed class InterventionsReportData
{
    public string TenantName { get; init; } = null!;
    public DateOnly DateFrom { get; init; }
    public DateOnly DateTo { get; init; }

    /// <summary>The chosen filters in words, e.g. "All buildings" or the building name.</summary>
    public string BuildingFilter { get; init; } = null!;
    public string StatusFilter { get; init; } = null!;

    public DateTime GeneratedAtUtc { get; init; }

    /// <summary>All matching work orders; <see cref="Rows"/> may hold fewer (see MaxRows).</summary>
    public int TotalCount { get; init; }
    public int TotalMinutes { get; init; }
    public IReadOnlyList<StatusCount> CountByStatus { get; init; } = [];
    public IReadOnlyList<InterventionsReportRow> Rows { get; init; } = [];
}

public sealed class InterventionsReportRow
{
    public int WorkOrderId { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public string RequestTitle { get; init; } = null!;
    public string BuildingName { get; init; } = null!;
    public string? UnitLabel { get; init; }
    public string TechnicianName { get; init; } = null!;
    public string StatusName { get; init; } = null!;
    public int TotalMinutes { get; init; }
}

public sealed class StatusCount
{
    public string StatusName { get; init; } = null!;
    public int Count { get; init; }
}

/// <summary>Everything the single work order PDF shows.</summary>
public sealed class WorkOrderReportData
{
    public string TenantName { get; init; } = null!;
    public int WorkOrderId { get; init; }
    public string StatusName { get; init; } = null!;
    public string TechnicianName { get; init; } = null!;
    public string? AssignmentNote { get; init; }
    public DateTime CreatedAtUtc { get; init; }

    public int RequestId { get; init; }
    public string RequestTitle { get; init; } = null!;
    public string RequestDescription { get; init; } = null!;
    public string PriorityName { get; init; } = null!;
    public string ReportedBy { get; init; } = null!;

    public string BuildingName { get; init; } = null!;
    public string? BuildingAddress { get; init; }
    public string? UnitLabel { get; init; }
    public string? AssetName { get; init; }

    public int TotalMinutes { get; init; }
    public IReadOnlyList<WorkOrderReportLog> Logs { get; init; } = [];
    public DateTime GeneratedAtUtc { get; init; }
}

public sealed class WorkOrderReportLog
{
    public DateTime CreatedAtUtc { get; init; }
    public string Note { get; init; } = null!;
    public int MinutesSpent { get; init; }
}
