using System.Text.Json;
using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.AuditLog.Queries.List;

public sealed class ListAuditLogQueryHandler
    : IRequestHandler<ListAuditLogQuery, PageResult<ListAuditLogQueryDto>>
{
    private const string RequestType = AuditLogEntity.EntityTypes.MaintenanceRequest;
    private const string WorkOrderType = AuditLogEntity.EntityTypes.WorkOrder;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListAuditLogQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<PageResult<ListAuditLogQueryDto>> Handle(ListAuditLogQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        var query = _ctx.AuditLogs.AsNoTracking().Where(a => a.TenantId == tenantId);

        if (!string.IsNullOrEmpty(request.EntityType))
            query = query.Where(a => a.EntityType == request.EntityType);

        if (!string.IsNullOrEmpty(request.Action))
            query = query.Where(a => a.Action == request.Action);

        if (request.UserId.HasValue)
            query = query.Where(a => a.UserId == request.UserId);

        if (request.RequestId.HasValue)
        {
            var requestId = request.RequestId.Value;
            query = query.Where(a =>
                (a.EntityType == RequestType && a.EntityId == requestId)
                || (a.EntityType == WorkOrderType
                    && _ctx.WorkOrders.Any(w => w.Id == a.EntityId && w.RequestId == requestId)));
        }

        if (request.DateFrom.HasValue)
        {
            var from = request.DateFrom.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.CreatedAtUtc >= from);
        }

        if (request.DateTo.HasValue)
        {
            var toExclusive = request.DateTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.CreatedAtUtc < toExclusive);
        }

        var rows = query
            .OrderByDescending(a => a.CreatedAtUtc)
            .ThenByDescending(a => a.Id)
            .Select(a => new AuditRow
            {
                Id = a.Id,
                CreatedAtUtc = a.CreatedAtUtc,
                UserName = a.User != null ? a.User.FirstName + " " + a.User.LastName : null,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                Action = a.Action,
                Changes = a.Changes,
                RequestId = a.EntityType == RequestType
                    ? a.EntityId
                    : _ctx.WorkOrders.Where(w => w.Id == a.EntityId).Select(w => (int?)w.RequestId).FirstOrDefault(),
                RequestTitle = a.EntityType == RequestType
                    ? _ctx.MaintenanceRequests.Where(r => r.Id == a.EntityId).Select(r => r.Title).FirstOrDefault()
                    : _ctx.WorkOrders.Where(w => w.Id == a.EntityId).Select(w => w.Request.Title).FirstOrDefault()
            });

        var page = await PageResult<AuditRow>.FromQueryableAsync(rows, request.Paging, ct);

        // The changes are stored as JSON; they are read back only for the one page that is shown.
        return page.Map(r => new ListAuditLogQueryDto
        {
            Id = r.Id,
            CreatedAtUtc = r.CreatedAtUtc,
            UserName = r.UserName,
            EntityType = r.EntityType,
            EntityId = r.EntityId,
            Action = r.Action,
            RequestId = r.RequestId,
            RequestTitle = r.RequestTitle,
            Changes = JsonSerializer.Deserialize<List<AuditChange>>(r.Changes, JsonOptions) ?? []
        });
    }

    private sealed class AuditRow
    {
        public int Id { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public string? UserName { get; init; }
        public string EntityType { get; init; } = null!;
        public int EntityId { get; init; }
        public string Action { get; init; } = null!;
        public string Changes { get; init; } = null!;
        public int? RequestId { get; init; }
        public string? RequestTitle { get; init; }
    }
}
