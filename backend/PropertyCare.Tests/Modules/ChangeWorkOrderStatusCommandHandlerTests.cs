using Microsoft.EntityFrameworkCore;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Modules.WorkOrders.Commands.ChangeStatus;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class ChangeWorkOrderStatusCommandHandlerTests
{
    // Seeded ids: work order statuses 1 ASSIGNED, 2 IN_PROGRESS, 3 ON_HOLD, 4 COMPLETED, 5 CANCELLED;
    // request statuses 2 ASSIGNED, 3 IN_PROGRESS, 4 ON_HOLD, 5 COMPLETED, 6 CANCELLED.

    [Theory]
    [InlineData(WorkOrderStatusEntity.Codes.Assigned, WorkOrderStatusEntity.Codes.InProgress, true)]
    [InlineData(WorkOrderStatusEntity.Codes.InProgress, WorkOrderStatusEntity.Codes.OnHold, true)]
    [InlineData(WorkOrderStatusEntity.Codes.InProgress, WorkOrderStatusEntity.Codes.Completed, true)]
    [InlineData(WorkOrderStatusEntity.Codes.OnHold, WorkOrderStatusEntity.Codes.InProgress, true)]
    [InlineData(WorkOrderStatusEntity.Codes.OnHold, WorkOrderStatusEntity.Codes.Cancelled, true)]
    [InlineData(WorkOrderStatusEntity.Codes.Assigned, WorkOrderStatusEntity.Codes.Completed, false)]
    [InlineData(WorkOrderStatusEntity.Codes.Completed, WorkOrderStatusEntity.Codes.InProgress, false)]
    [InlineData(WorkOrderStatusEntity.Codes.Cancelled, WorkOrderStatusEntity.Codes.InProgress, false)]
    public void Transitions_FollowTheMatrix(string from, string to, bool expected)
    {
        Assert.Equal(expected, WorkOrderStatusTransitions.IsAllowed(from, to));
    }

    [Fact]
    public async Task Handle_Complete_UpdatesOrderRequestHistoryAndNotifies()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var (technician, reporter, request, workOrder) = Seed(ctx, workOrderStatusId: 2, requestStatusId: 3);
        var admin = TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");

        var handler = new ChangeWorkOrderStatusCommandHandler(ctx, new FakeCurrentUser { UserId = technician.Id });

        // Act
        await handler.Handle(new ChangeWorkOrderStatusCommand
        {
            WorkOrderId = workOrder.Id,
            StatusCode = WorkOrderStatusEntity.Codes.Completed
        }, CancellationToken.None);

        // Assert
        Assert.Equal(4, (await ctx.WorkOrders.SingleAsync(w => w.Id == workOrder.Id)).StatusId);
        Assert.Equal(5, (await ctx.MaintenanceRequests.SingleAsync(r => r.Id == request.Id)).StatusId);

        var history = await ctx.RequestStatusHistories.SingleAsync(h => h.RequestId == request.Id);
        Assert.Equal(3, history.FromStatusId);
        Assert.Equal(5, history.ToStatusId);
        Assert.Equal(technician.Id, history.ChangedByUserId);

        var notifications = await ctx.Notifications.ToListAsync();
        Assert.Contains(notifications, n => n.UserId == reporter.Id && n.Type == NotificationType.Completed);
        Assert.Contains(notifications, n => n.UserId == admin.Id && n.Type == NotificationType.Completed);
    }

    [Fact]
    public async Task Handle_TransitionNotInMatrix_ThrowsConflictAndSavesNothing()
    {
        // Arrange - ASSIGNED cannot jump straight to COMPLETED.
        await using var ctx = TestDbContextFactory.Create();
        var (technician, _, request, workOrder) = Seed(ctx, workOrderStatusId: 1, requestStatusId: 2);

        var handler = new ChangeWorkOrderStatusCommandHandler(ctx, new FakeCurrentUser { UserId = technician.Id });

        // Act + Assert
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new ChangeWorkOrderStatusCommand
        {
            WorkOrderId = workOrder.Id,
            StatusCode = WorkOrderStatusEntity.Codes.Completed
        }, CancellationToken.None));

        Assert.Equal(1, (await ctx.WorkOrders.SingleAsync(w => w.Id == workOrder.Id)).StatusId);
        Assert.False(await ctx.RequestStatusHistories.AnyAsync(h => h.RequestId == request.Id));
        Assert.False(await ctx.Notifications.AnyAsync());
    }

    [Fact]
    public async Task Handle_OtherTechniciansOrder_ThrowsNotFound()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var (_, _, _, workOrder) = Seed(ctx, workOrderStatusId: 1, requestStatusId: 2);
        var otherTechnician = TestData.AddUser(ctx, roleId: 2, email: "other@test.ba");

        var handler = new ChangeWorkOrderStatusCommandHandler(ctx, new FakeCurrentUser { UserId = otherTechnician.Id });

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new ChangeWorkOrderStatusCommand
        {
            WorkOrderId = workOrder.Id,
            StatusCode = WorkOrderStatusEntity.Codes.InProgress
        }, CancellationToken.None));
    }

    private static (AppUserEntity Technician, AppUserEntity Reporter, MaintenanceRequestEntity Request, WorkOrderEntity WorkOrder)
        Seed(DatabaseContext ctx, int workOrderStatusId, int requestStatusId)
    {
        var reporter = TestData.AddUser(ctx, roleId: 3, email: "reporter@test.ba");
        var technician = TestData.AddUser(ctx, roleId: 2, email: "tech@test.ba");
        var building = TestData.AddBuilding(ctx);

        var request = new MaintenanceRequestEntity
        {
            TenantId = 1,
            BuildingId = building.Id,
            CreatedByUserId = reporter.Id,
            PriorityId = 3,
            StatusId = requestStatusId,
            Title = "Leaking pipe",
            Description = "Water under the sink."
        };
        var workOrder = new WorkOrderEntity
        {
            TenantId = 1,
            Request = request,
            AssignedToUserId = technician.Id,
            StatusId = workOrderStatusId
        };
        ctx.MaintenanceRequests.Add(request);
        ctx.WorkOrders.Add(workOrder);
        ctx.SaveChanges();

        return (technician, reporter, request, workOrder);
    }
}
