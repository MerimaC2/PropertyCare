using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.AuditLog.Queries.List;

public sealed class ListAuditLogQueryDto
{
    public int Id { get; init; }
    public DateTime CreatedAtUtc { get; init; }

    /// <summary>Null when the change was not made by a signed-in user (seeding, system work).</summary>
    public string? UserName { get; init; }

    public string EntityType { get; init; } = null!;
    public int EntityId { get; init; }
    public string Action { get; init; } = null!;

    /// <summary>The request the row belongs to (for a work order, its request), for the link and the title.</summary>
    public int? RequestId { get; init; }
    public string? RequestTitle { get; init; }

    public IReadOnlyList<AuditChange> Changes { get; init; } = [];
}
