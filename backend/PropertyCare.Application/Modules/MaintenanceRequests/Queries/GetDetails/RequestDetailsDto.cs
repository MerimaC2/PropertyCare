namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.GetDetails;

/// <summary>Everything about one request: location, people, work order, photos, history and comments.</summary>
public sealed class RequestDetailsDto
{
    public int Id { get; set; }
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;

    public string BuildingName { get; set; } = null!;
    public string? BuildingAddress { get; set; }
    public string? UnitLabel { get; set; }
    public string? AssetName { get; set; }

    public string PriorityName { get; set; } = null!;
    public string PriorityAbrv { get; set; } = null!;
    public string StatusName { get; set; } = null!;
    public string StatusAbrv { get; set; } = null!;
    public bool StatusIsTerminal { get; set; }

    public string CreatedByName { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>The latest work order of the request, or null while it waits for triage.</summary>
    public RequestWorkOrderDto? WorkOrder { get; set; }

    public IReadOnlyList<RequestImageDto> Images { get; set; } = [];
    public IReadOnlyList<RequestStatusHistoryDto> History { get; set; } = [];
    public IReadOnlyList<RequestCommentDto> Comments { get; set; } = [];
}

public sealed class RequestWorkOrderDto
{
    public int Id { get; set; }
    public string TechnicianName { get; set; } = null!;
    public string StatusName { get; set; } = null!;

    /// <summary>Note the administrator wrote when assigning the request.</summary>
    public string? Note { get; set; }

    public int TotalMinutes { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>True when the current user is the assigned technician, so the screen can offer "Add work log".</summary>
    public bool IsMine { get; set; }

    /// <summary>Completed or cancelled: no more work can be logged.</summary>
    public bool StatusIsTerminal { get; set; }

    /// <summary>The logged work, newest first. Only for administrators and technicians; empty for the reporter.</summary>
    public IReadOnlyList<RequestWorkLogDto> Logs { get; set; } = [];
}

/// <summary>One entry of work the technician logged on the work order.</summary>
public sealed class RequestWorkLogDto
{
    public int Id { get; set; }
    public string Note { get; set; } = null!;
    public int MinutesSpent { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>One row of the status timeline.</summary>
public sealed class RequestStatusHistoryDto
{
    public string? FromStatusName { get; set; }
    public string ToStatusName { get; set; } = null!;
    public string ChangedByName { get; set; } = null!;
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
