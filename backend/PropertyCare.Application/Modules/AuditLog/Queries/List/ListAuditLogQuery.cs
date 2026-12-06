using PropertyCare.Application.Common;

namespace PropertyCare.Application.Modules.AuditLog.Queries.List;

/// <summary>Paged audit log of the administrator's tenant, newest first.</summary>
public sealed class ListAuditLogQuery : BasePagedQuery<ListAuditLogQueryDto>
{
    /// <summary>MaintenanceRequest or WorkOrder.</summary>
    public string? EntityType { get; set; }

    /// <summary>Created, Updated or Deleted.</summary>
    public string? Action { get; set; }

    /// <summary>Who made the change.</summary>
    public int? UserId { get; set; }

    /// <summary>Everything about one request: its own rows plus the rows of its work orders.</summary>
    public int? RequestId { get; set; }

    /// <summary>UTC calendar days, "to" inclusive - the same rule as the triage list.</summary>
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
}
