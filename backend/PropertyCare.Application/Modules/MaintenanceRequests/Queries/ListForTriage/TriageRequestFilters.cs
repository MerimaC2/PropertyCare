using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListForTriage;

/// <summary>The triage filters and sorting, shared by the paged list and the export.</summary>
public interface ITriageRequestFilters
{
    string? Search { get; }
    int? StatusId { get; }
    int? PriorityId { get; }
    int? BuildingId { get; }
    DateOnly? DateFrom { get; }
    DateOnly? DateTo { get; }
    string? SortBy { get; }
    bool SortDesc { get; }
}

/// <summary>
/// One implementation of the triage filters, sorting and row shape. The list and the export both use
/// it, so an export always contains exactly the rows the admin sees on the screen.
/// </summary>
public static class TriageRequestQuery
{
    public static IQueryable<MaintenanceRequestEntity> ApplyFilters(
        this IQueryable<MaintenanceRequestEntity> query, ITriageRequestFilters filters)
    {
        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var search = filters.Search.Trim().ToLower();
            query = query.Where(r => r.Title.ToLower().Contains(search));
        }

        if (filters.StatusId.HasValue)
            query = query.Where(r => r.StatusId == filters.StatusId);

        if (filters.PriorityId.HasValue)
            query = query.Where(r => r.PriorityId == filters.PriorityId);

        if (filters.BuildingId.HasValue)
            query = query.Where(r => r.BuildingId == filters.BuildingId);

        // Same rule as on the reporter list: UTC calendar days, "to" inclusive.
        if (filters.DateFrom.HasValue)
        {
            var from = filters.DateFrom.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(r => r.CreatedAtUtc >= from);
        }

        if (filters.DateTo.HasValue)
        {
            var toExclusive = filters.DateTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(r => r.CreatedAtUtc < toExclusive);
        }

        return query;
    }

    public static IQueryable<MaintenanceRequestEntity> ApplySort(
        this IQueryable<MaintenanceRequestEntity> query, ITriageRequestFilters filters) =>
        (filters.SortBy?.ToLowerInvariant(), filters.SortDesc) switch
        {
            ("title", false) => query.OrderBy(r => r.Title),
            ("title", true) => query.OrderByDescending(r => r.Title),
            ("building", false) => query.OrderBy(r => r.Building.Name),
            ("building", true) => query.OrderByDescending(r => r.Building.Name),
            ("priority", false) => query.OrderBy(r => r.Priority.SlaHours),
            ("priority", true) => query.OrderByDescending(r => r.Priority.SlaHours),
            ("status", false) => query.OrderBy(r => r.Status.Name),
            ("status", true) => query.OrderByDescending(r => r.Status.Name),
            ("createdby", false) => query.OrderBy(r => r.CreatedByUser.FirstName).ThenBy(r => r.CreatedByUser.LastName),
            ("createdby", true) => query.OrderByDescending(r => r.CreatedByUser.FirstName).ThenByDescending(r => r.CreatedByUser.LastName),
            (_, false) => query.OrderBy(r => r.CreatedAtUtc),
            _ => query.OrderByDescending(r => r.CreatedAtUtc)
        };

    public static IQueryable<ListTriageRequestsQueryDto> ProjectToDto(this IQueryable<MaintenanceRequestEntity> query) =>
        query.Select(r => new ListTriageRequestsQueryDto
        {
            Id = r.Id,
            Title = r.Title,
            Description = r.Description,
            BuildingName = r.Building.Name,
            UnitLabel = r.Unit != null ? r.Unit.Label : null,
            PriorityName = r.Priority.Name,
            PriorityAbrv = r.Priority.Abrv,
            StatusName = r.Status.Name,
            StatusAbrv = r.Status.Abrv,
            StatusIsTerminal = r.Status.IsTerminal,
            CreatedByName = r.CreatedByUser.FirstName + " " + r.CreatedByUser.LastName,
            AssignedToName = r.WorkOrders
                .Where(w => !w.IsDeleted && !w.Status.IsTerminal)
                .OrderByDescending(w => w.CreatedAtUtc)
                .Select(w => w.AssignedToUser.FirstName + " " + w.AssignedToUser.LastName)
                .FirstOrDefault(),
            CreatedAtUtc = r.CreatedAtUtc
        });
}
