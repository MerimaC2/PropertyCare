using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.Interventions.Queries.ListMine;

public sealed class ListMyInterventionsQueryHandler
    : IRequestHandler<ListMyInterventionsQuery, PageResult<InterventionDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListMyInterventionsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<PageResult<InterventionDto>> Handle(
        ListMyInterventionsQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("User is not authenticated.");

        var query = _ctx.WorkOrders.AsNoTracking()
            .Where(w => w.AssignedToUserId == userId && !w.IsDeleted);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(w => w.Request.Title.Contains(term) || w.Request.Building.Name.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.StatusCode))
            query = query.Where(w => w.Status.Abrv == request.StatusCode);

        if (request.DateFrom.HasValue)
        {
            var from = request.DateFrom.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(w => w.CreatedAtUtc >= from);
        }

        if (request.DateTo.HasValue)
        {
            // The end date is inclusive: everything before midnight of the next day.
            var toExclusive = request.DateTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(w => w.CreatedAtUtc < toExclusive);
        }

        var projected = query
            .OrderByDescending(w => w.CreatedAtUtc)
            .Select(w => new InterventionDto
            {
                WorkOrderId = w.Id,
                RequestId = w.RequestId,
                RequestTitle = w.Request.Title,
                BuildingName = w.Request.Building.Name,
                StatusName = w.Status.Name,
                StatusCode = w.Status.Abrv,
                StatusIsTerminal = w.Status.IsTerminal,
                CreatedAtUtc = w.CreatedAtUtc,
                TotalMinutes = w.WorkLogs.Where(l => !l.IsDeleted).Sum(l => l.MinutesSpent),
                Logs = w.WorkLogs
                    .Where(l => !l.IsDeleted)
                    .OrderByDescending(l => l.CreatedAtUtc)
                    .Select(l => new WorkLogDto
                    {
                        Id = l.Id,
                        Note = l.Note,
                        MinutesSpent = l.MinutesSpent,
                        CreatedAtUtc = l.CreatedAtUtc
                    })
                    .ToList()
            });

        var page = await PageResult<InterventionDto>.FromQueryableAsync(projected, request.Paging, ct);

        // The next statuses come from the transition matrix in code, so they are filled in after the query.
        foreach (var item in page.Items)
            item.NextStatusCodes = WorkOrderStatusTransitions.NextFrom(item.StatusCode);

        return page;
    }
}
