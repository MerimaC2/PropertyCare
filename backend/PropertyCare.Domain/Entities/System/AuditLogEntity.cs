using PropertyCare.Domain.Common;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.Domain.Entities.System;

/// <summary>
/// One recorded change to a maintenance request or a work order: who, what and when.
/// Rows are written by the database context on save, never by handlers, and are never edited.
/// </summary>
public sealed class AuditLogEntity : BaseEntity, ITenantScoped
{
    public int TenantId { get; set; }
    public TenantEntity Tenant { get; set; } = null!;

    /// <summary>Who made the change. Null when nobody was signed in (seeding, system work).</summary>
    public int? UserId { get; set; }
    public AppUserEntity? User { get; set; }

    /// <summary>One of <see cref="EntityTypes"/>.</summary>
    public string EntityType { get; set; } = null!;
    public int EntityId { get; set; }

    /// <summary>One of <see cref="Actions"/>.</summary>
    public string Action { get; set; } = null!;

    /// <summary>The changed fields as a JSON array of <see cref="AuditChange"/>, with readable values.</summary>
    public string Changes { get; set; } = "[]";

    public static class EntityTypes
    {
        public const string MaintenanceRequest = "MaintenanceRequest";
        public const string WorkOrder = "WorkOrder";

        public static readonly string[] All = [MaintenanceRequest, WorkOrder];
    }

    public static class Actions
    {
        public const string Created = "Created";
        public const string Updated = "Updated";
        public const string Deleted = "Deleted";

        public static readonly string[] All = [Created, Updated, Deleted];
    }

    public static class Constraints
    {
        public const int EntityTypeMaxLength = 50;
        public const int ActionMaxLength = 20;
    }
}

/// <summary>One changed field. From is null on create, values are already readable (names, not ids).</summary>
public sealed record AuditChange(string Field, string? From, string? To);
