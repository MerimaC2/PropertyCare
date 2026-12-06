using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using PropertyCare.Domain.Common;
using PropertyCare.Domain.Entities.Facilities;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Infrastructure.Database.Auditing;

/// <summary>
/// Turns tracked changes to maintenance requests and work orders into audit log rows.
/// Works in two steps around the real save: <see cref="Collect"/> before it, while the old values are
/// still known, and <see cref="BuildAsync"/> after it, when new records have their ids and foreign keys
/// can be turned into names ("New" instead of 1).
/// </summary>
internal static class AuditTrail
{
    internal enum Lookup { None, RequestStatus, WorkOrderStatus, Priority, User, Building, Unit, Asset, Request }

    /// <summary>An audited property and the label the audit screen shows for it.</summary>
    internal sealed record Field(string Property, string Label, Lookup Lookup = Lookup.None);

    /// <summary>
    /// What is audited, per entity. Timestamps, tenant and the creator are left out on purpose: they
    /// never change after create, or they are already the "when" and "who" of the row itself.
    /// </summary>
    private static readonly Dictionary<Type, (string EntityType, Field[] Fields)> Tracked = new()
    {
        [typeof(MaintenanceRequestEntity)] = (AuditLogEntity.EntityTypes.MaintenanceRequest,
        [
            new(nameof(MaintenanceRequestEntity.Title), "Title"),
            new(nameof(MaintenanceRequestEntity.Description), "Description"),
            new(nameof(MaintenanceRequestEntity.BuildingId), "Building", Lookup.Building),
            new(nameof(MaintenanceRequestEntity.UnitId), "Unit", Lookup.Unit),
            new(nameof(MaintenanceRequestEntity.AssetId), "Asset", Lookup.Asset),
            new(nameof(MaintenanceRequestEntity.PriorityId), "Priority", Lookup.Priority),
            new(nameof(MaintenanceRequestEntity.StatusId), "Status", Lookup.RequestStatus)
        ]),
        [typeof(WorkOrderEntity)] = (AuditLogEntity.EntityTypes.WorkOrder,
        [
            new(nameof(WorkOrderEntity.RequestId), "Request", Lookup.Request),
            new(nameof(WorkOrderEntity.AssignedToUserId), "Technician", Lookup.User),
            new(nameof(WorkOrderEntity.StatusId), "Status", Lookup.WorkOrderStatus),
            new(nameof(WorkOrderEntity.Note), "Note")
        ])
    };

    /// <summary>A change seen before the save. Old values are kept only for updated fields.</summary>
    internal sealed class PendingEntry
    {
        public required EntityEntry Entry { get; init; }
        public required string EntityType { get; init; }
        public required string Action { get; init; }
        public required Field[] Fields { get; init; }
        public Dictionary<string, object?> OldValues { get; } = new();
    }

    /// <summary>Step 1, before the save: which audited records are new, changed or soft-deleted.</summary>
    public static List<PendingEntry> Collect(ChangeTracker tracker)
    {
        var pending = new List<PendingEntry>();

        foreach (var entry in tracker.Entries())
        {
            if (!Tracked.TryGetValue(entry.Entity.GetType(), out var tracked))
                continue;

            if (entry.State == EntityState.Added)
            {
                pending.Add(new PendingEntry
                {
                    Entry = entry,
                    EntityType = tracked.EntityType,
                    Action = AuditLogEntity.Actions.Created,
                    Fields = tracked.Fields
                });
                continue;
            }

            if (entry.State != EntityState.Modified)
                continue;

            // The app never deletes rows, it sets IsDeleted - that is the "delete" worth recording.
            var isDeleted = entry.Property(nameof(BaseEntity.IsDeleted));
            var deleted = isDeleted.IsModified && (bool)isDeleted.CurrentValue! && !(bool)isDeleted.OriginalValue!;

            var item = new PendingEntry
            {
                Entry = entry,
                EntityType = tracked.EntityType,
                Action = deleted ? AuditLogEntity.Actions.Deleted : AuditLogEntity.Actions.Updated,
                Fields = tracked.Fields
            };

            foreach (var field in tracked.Fields)
            {
                var property = entry.Property(field.Property);
                if (property.IsModified && !Equals(property.OriginalValue, property.CurrentValue))
                    item.OldValues[field.Property] = property.OriginalValue;
            }

            // A save that touched only timestamps or fields nobody audits is not worth a row.
            if (deleted || item.OldValues.Count > 0)
                pending.Add(item);
        }

        return pending;
    }

    /// <summary>Step 2, after the save: build the rows, with names instead of ids.</summary>
    public static async Task<List<AuditLogEntity>> BuildAsync(
        DbContext ctx,
        List<PendingEntry> pending,
        int? userId,
        DateTime nowUtc,
        CancellationToken ct)
    {
        // Raw values first: (field, old id/text, new id/text) per entry.
        var raw = pending.Select(p => (Pending: p, Values: RawChanges(p))).ToList();

        // One query per kind of name, for every id that appears in this save.
        var ids = raw
            .SelectMany(r => r.Values)
            .Where(v => v.Field.Lookup != Lookup.None)
            .SelectMany(v => new[] { (v.Field.Lookup, v.From), (v.Field.Lookup, v.To) })
            .Where(x => x.Item2 is int)
            .GroupBy(x => x.Lookup, x => (int)x.Item2!)
            .ToDictionary(g => g.Key, g => g.Distinct().ToList());

        var names = new Dictionary<Lookup, Dictionary<int, string>>();
        foreach (var (lookup, list) in ids)
            names[lookup] = await LoadNamesAsync(ctx, lookup, list, ct);

        var rows = new List<AuditLogEntity>();
        foreach (var (p, values) in raw)
        {
            var entity = p.Entry.Entity;
            var changes = values
                .Select(v => new AuditChange(
                    v.Field.Label,
                    Format(v.Field.Lookup, v.From, names),
                    Format(v.Field.Lookup, v.To, names)))
                .ToList();

            rows.Add(new AuditLogEntity
            {
                TenantId = ((ITenantScoped)entity).TenantId,
                // Nobody signed in (seeding): a new request was still made by its reporter.
                UserId = userId ?? (p.Action == AuditLogEntity.Actions.Created && entity is MaintenanceRequestEntity r
                    ? r.CreatedByUserId
                    : null),
                EntityType = p.EntityType,
                EntityId = ((BaseEntity)entity).Id,
                Action = p.Action,
                Changes = JsonSerializer.Serialize(changes, JsonOptions),
                // A create happens when the record says it did (seeded rows are dated in the past).
                CreatedAtUtc = p.Action == AuditLogEntity.Actions.Created ? ((BaseEntity)entity).CreatedAtUtc : nowUtc
            });
        }

        return rows;
    }

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static List<(Field Field, object? From, object? To)> RawChanges(PendingEntry p)
    {
        var current = p.Entry.CurrentValues;

        if (p.Action == AuditLogEntity.Actions.Created)
        {
            // Everything that was filled in on create; empty optional fields say nothing.
            return p.Fields
                .Select(f => (f, (object?)null, current[f.Property]))
                .Where(x => x.Item3 is not null && x.Item3 is not "")
                .ToList();
        }

        return p.Fields
            .Where(f => p.OldValues.ContainsKey(f.Property))
            .Select(f => (f, p.OldValues[f.Property], current[f.Property]))
            .ToList();
    }

    private static string? Format(Lookup lookup, object? value, Dictionary<Lookup, Dictionary<int, string>> names)
    {
        if (value is null)
            return null;

        if (lookup == Lookup.None)
            return value.ToString();

        var id = (int)value;
        if (!names.TryGetValue(lookup, out var map) || !map.TryGetValue(id, out var name))
            return $"#{id}";

        return lookup == Lookup.Request ? $"#{id} {name}" : name;
    }

    private sealed record IdName(int Id, string Name);

    /// <summary>
    /// Filters are ignored: during seeding nobody is signed in and the tenant filters match nothing,
    /// and the ids come from the rows just saved, so they are the same tenant anyway.
    /// </summary>
    private static Task<Dictionary<int, string>> LoadNamesAsync(DbContext ctx, Lookup lookup, List<int> ids, CancellationToken ct)
    {
        IQueryable<IdName> query = lookup switch
        {
            Lookup.RequestStatus => ctx.Set<RequestStatusEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.Name)),
            Lookup.WorkOrderStatus => ctx.Set<WorkOrderStatusEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.Name)),
            Lookup.Priority => ctx.Set<RequestPriorityEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.Name)),
            Lookup.User => ctx.Set<AppUserEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.FirstName + " " + x.LastName)),
            Lookup.Building => ctx.Set<BuildingEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.Name)),
            Lookup.Unit => ctx.Set<UnitEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.Label)),
            Lookup.Asset => ctx.Set<AssetEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.Name)),
            Lookup.Request => ctx.Set<MaintenanceRequestEntity>().IgnoreQueryFilters()
                .Where(x => ids.Contains(x.Id)).Select(x => new IdName(x.Id, x.Title)),
            _ => throw new ArgumentOutOfRangeException(nameof(lookup))
        };

        return query.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name, ct);
    }
}
