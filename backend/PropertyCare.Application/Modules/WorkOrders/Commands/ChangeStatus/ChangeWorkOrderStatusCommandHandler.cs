using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.WorkOrders.Commands.ChangeStatus;

public sealed class ChangeWorkOrderStatusCommandHandler : IRequestHandler<ChangeWorkOrderStatusCommand, int>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ChangeWorkOrderStatusCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<int> Handle(ChangeWorkOrderStatusCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("User is not authenticated.");
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        // 1. Only the assigned technician can move their own work order.
        var workOrder = await _ctx.WorkOrders
            .Include(w => w.Status)
            .Include(w => w.AssignedToUser)
            .Include(w => w.Request)
            .FirstOrDefaultAsync(
                w => w.Id == request.WorkOrderId
                    && w.AssignedToUserId == userId
                    && w.TenantId == tenantId
                    && !w.IsDeleted,
                ct)
            ?? throw new NotFoundException("Work order not found.");

        var newWorkOrderStatus = await _ctx.WorkOrderStatuses
            .FirstOrDefaultAsync(
                s => s.Abrv == request.StatusCode && s.TenantId == tenantId && !s.IsDeleted, ct)
            ?? throw new NotFoundException("Work order status is not configured.");

        // 2. The change must be in the transition matrix.
        if (!WorkOrderStatusTransitions.IsAllowed(workOrder.Status.Abrv, newWorkOrderStatus.Abrv))
            throw new ConflictException(
                $"A work order cannot go from {workOrder.Status.Name} to {newWorkOrderStatus.Name}.");

        // Request statuses use the same codes as work order statuses.
        var newRequestStatus = await _ctx.RequestStatuses
            .FirstOrDefaultAsync(
                s => s.Abrv == request.StatusCode && s.TenantId == tenantId && !s.IsDeleted, ct)
            ?? throw new NotFoundException("Request status is not configured.");

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var maintenanceRequest = workOrder.Request;

        // 3. Work order status, request status, history row and notifications - one save.
        workOrder.StatusId = newWorkOrderStatus.Id;

        if (maintenanceRequest.StatusId != newRequestStatus.Id)
        {
            _ctx.RequestStatusHistories.Add(new RequestStatusHistoryEntity
            {
                RequestId = maintenanceRequest.Id,
                FromStatusId = maintenanceRequest.StatusId,
                ToStatusId = newRequestStatus.Id,
                ChangedByUserId = userId,
                Note = note ?? $"{newWorkOrderStatus.Name} by {workOrder.AssignedToUser.FullName}."
            });
            maintenanceRequest.StatusId = newRequestStatus.Id;
        }

        var isCompleted = request.StatusCode == WorkOrderStatusEntity.Codes.Completed;
        var title = $"Request {newWorkOrderStatus.Name.ToLowerInvariant()}";
        var message = $"\"{maintenanceRequest.Title}\" is now {newWorkOrderStatus.Name.ToLowerInvariant()}.";

        _ctx.Notifications.Add(new NotificationEntity
        {
            TenantId = tenantId,
            UserId = maintenanceRequest.CreatedByUserId,
            Type = isCompleted ? NotificationType.Completed : NotificationType.General,
            Title = title,
            Message = message
        });

        // Administrators only need to know when the order is closed.
        if (newWorkOrderStatus.IsTerminal)
        {
            var adminIds = await _ctx.Users
                .Where(u => u.TenantId == tenantId
                    && u.IsActive
                    && !u.IsDeleted
                    && u.Role.Name == UserRoleEntity.Names.Administrator)
                .Select(u => u.Id)
                .ToListAsync(ct);

            foreach (var adminId in adminIds)
            {
                _ctx.Notifications.Add(new NotificationEntity
                {
                    TenantId = tenantId,
                    UserId = adminId,
                    Type = isCompleted ? NotificationType.Completed : NotificationType.General,
                    Title = title,
                    Message = $"{workOrder.AssignedToUser.FullName}: {message}"
                });
            }
        }

        await _ctx.SaveChangesAsync(ct);

        return workOrder.Id;
    }
}
