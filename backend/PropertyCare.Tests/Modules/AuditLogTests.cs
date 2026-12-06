using Microsoft.EntityFrameworkCore;
using PropertyCare.Application.Modules.AuditLog.Queries.List;
using PropertyCare.Application.Modules.WorkOrders.Commands.ChangeStatus;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class AuditLogTests
{
    // Seeded names: request statuses 1 New, 2 Assigned, 3 In progress; work order statuses
    // 1 Assigned, 2 In progress; priorities 2 Medium, 3 High.

    [Fact]
    public async Task NewRequest_IsRecordedAsCreated_WithNamesAndTheSignedInUser()
    {
        var db = TestDbContextFactory.NewDatabaseName();
        int reporterId, buildingId;
        await using (var setup = TestDbContextFactory.Create(databaseName: db))
        {
            reporterId = TestData.AddUser(setup, roleId: 3, email: "rep@test.ba").Id;
            buildingId = TestData.AddBuilding(setup, "North").Id;
        }

        await using var ctx = TestDbContextFactory.Create(databaseName: db, userId: reporterId);
        var request = NewRequest(buildingId, reporterId, statusId: 1);
        ctx.MaintenanceRequests.Add(request);
        await ctx.SaveChangesAsync();

        var row = await ctx.AuditLogs.SingleAsync();
        Assert.Equal(AuditLogEntity.EntityTypes.MaintenanceRequest, row.EntityType);
        Assert.Equal(request.Id, row.EntityId);
        Assert.Equal(AuditLogEntity.Actions.Created, row.Action);
        Assert.Equal(reporterId, row.UserId);
        Assert.Equal(1, row.TenantId);

        var changes = Parse(row);
        Assert.Contains(new AuditChange("Building", null, "North"), changes);
        Assert.Contains(new AuditChange("Priority", null, "High"), changes);
        Assert.Contains(new AuditChange("Status", null, "New"), changes);
        // An empty optional field is not listed
        Assert.DoesNotContain(changes, c => c.Field == "Unit");
    }

    [Fact]
    public async Task StatusChange_RecordsOldAndNewNames_ForTheWorkOrderAndItsRequest()
    {
        var db = TestDbContextFactory.NewDatabaseName();
        AppUserEntity technician;
        WorkOrderEntity workOrder;
        await using (var setup = TestDbContextFactory.Create(databaseName: db))
        {
            (technician, workOrder) = SeedWorkOrder(setup);
        }

        await using var ctx = TestDbContextFactory.Create(databaseName: db, userId: technician.Id);
        await new ChangeWorkOrderStatusCommandHandler(ctx, new FakeCurrentUser { UserId = technician.Id })
            .Handle(new ChangeWorkOrderStatusCommand
            {
                WorkOrderId = workOrder.Id,
                StatusCode = WorkOrderStatusEntity.Codes.InProgress
            }, CancellationToken.None);

        var rows = await ctx.AuditLogs.ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(AuditLogEntity.Actions.Updated, r.Action));
        Assert.All(rows, r => Assert.Equal(technician.Id, r.UserId));

        var orderRow = rows.Single(r => r.EntityType == AuditLogEntity.EntityTypes.WorkOrder);
        Assert.Equal(workOrder.Id, orderRow.EntityId);
        Assert.Equal([new AuditChange("Status", "Assigned", "In progress")], Parse(orderRow));

        var requestRow = rows.Single(r => r.EntityType == AuditLogEntity.EntityTypes.MaintenanceRequest);
        Assert.Equal(workOrder.RequestId, requestRow.EntityId);
        Assert.Equal([new AuditChange("Status", "Assigned", "In progress")], Parse(requestRow));
    }

    [Fact]
    public async Task SaveThatChangesNothingAudited_WritesNoRow()
    {
        var db = TestDbContextFactory.NewDatabaseName();
        await using (var setup = TestDbContextFactory.Create(databaseName: db))
        {
            SeedWorkOrder(setup);
        }

        await using var ctx = TestDbContextFactory.Create(databaseName: db, userId: 1);
        var request = await ctx.MaintenanceRequests.SingleAsync();

        // Same value again, and a comment: neither is a change to an audited field
        request.Title = request.Title;
        ctx.RequestComments.Add(new RequestCommentEntity { TenantId = 1, RequestId = request.Id, UserId = request.CreatedByUserId, Text = "Any news?" });
        await ctx.SaveChangesAsync();

        Assert.False(await ctx.AuditLogs.AnyAsync());
    }

    [Fact]
    public async Task SoftDelete_IsRecordedAsDeleted()
    {
        var db = TestDbContextFactory.NewDatabaseName();
        await using (var setup = TestDbContextFactory.Create(databaseName: db))
        {
            SeedWorkOrder(setup);
        }

        await using var ctx = TestDbContextFactory.Create(databaseName: db, userId: 1);
        var workOrder = await ctx.WorkOrders.SingleAsync();
        workOrder.IsDeleted = true;
        await ctx.SaveChangesAsync();

        var row = await ctx.AuditLogs.SingleAsync();
        Assert.Equal(AuditLogEntity.Actions.Deleted, row.Action);
        Assert.Equal(workOrder.Id, row.EntityId);
    }

    [Fact]
    public async Task WithoutASignedInUser_ANewRequestIsCreditedToItsReporter_AtItsOwnDate()
    {
        // This is what seeding looks like: nobody is signed in and the rows are dated in the past.
        await using var ctx = TestDbContextFactory.Create();
        var reporter = TestData.AddUser(ctx, roleId: 3, email: "rep@test.ba");
        var building = TestData.AddBuilding(ctx);
        var createdAt = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);

        var request = NewRequest(building.Id, reporter.Id, statusId: 1);
        request.CreatedAtUtc = createdAt;
        ctx.MaintenanceRequests.Add(request);
        await ctx.SaveChangesAsync();

        var row = await ctx.AuditLogs.SingleAsync();
        Assert.Equal(reporter.Id, row.UserId);
        Assert.Equal(createdAt, row.CreatedAtUtc);
    }

    [Fact]
    public async Task List_ForOneRequest_IncludesItsWorkOrders_NewestFirst_AndOnlyTheOwnTenant()
    {
        var db = TestDbContextFactory.NewDatabaseName();
        AppUserEntity technician;
        WorkOrderEntity workOrder;
        int otherRequestId;
        await using (var setup = TestDbContextFactory.Create(databaseName: db))
        {
            (technician, workOrder) = SeedWorkOrder(setup);
            var otherRequest = NewRequest(workOrder.Request.BuildingId, technician.Id, statusId: 1);
            otherRequest.Title = "Other request";
            setup.MaintenanceRequests.Add(otherRequest);
            setup.SaveChanges();
            otherRequestId = otherRequest.Id;

            // A row of another tenant about the same request id must never show up
            setup.AuditLogs.Add(new AuditLogEntity
            {
                TenantId = 2,
                EntityType = AuditLogEntity.EntityTypes.MaintenanceRequest,
                EntityId = workOrder.RequestId,
                Action = AuditLogEntity.Actions.Updated,
                CreatedAtUtc = DateTime.UtcNow.AddDays(1)
            });
            setup.SaveChanges();
        }

        await using var ctx = TestDbContextFactory.Create(databaseName: db, userId: technician.Id);
        var user = new FakeCurrentUser { UserId = technician.Id, TenantId = 1 };
        await new ChangeWorkOrderStatusCommandHandler(ctx, user).Handle(
            new ChangeWorkOrderStatusCommand { WorkOrderId = workOrder.Id, StatusCode = WorkOrderStatusEntity.Codes.InProgress },
            CancellationToken.None);
        var other = await ctx.MaintenanceRequests.SingleAsync(r => r.Id == otherRequestId);
        other.PriorityId = 2;
        await ctx.SaveChangesAsync();

        var handler = new ListAuditLogQueryHandler(ctx, user);
        var page = await handler.Handle(new ListAuditLogQuery { RequestId = workOrder.RequestId }, CancellationToken.None);

        Assert.Equal(2, page.TotalItems);
        Assert.Contains(page.Items, i => i.EntityType == AuditLogEntity.EntityTypes.WorkOrder && i.EntityId == workOrder.Id);
        Assert.All(page.Items, i => Assert.Equal(workOrder.RequestId, i.RequestId));
        Assert.All(page.Items, i => Assert.Equal("Leaking pipe", i.RequestTitle));
        Assert.All(page.Items, i => Assert.Equal("Test User", i.UserName));
        Assert.True(page.Items[0].Id > page.Items[1].Id);
        Assert.Equal(new AuditChange("Status", "Assigned", "In progress"), page.Items[0].Changes.Single());

        // Without the request filter: the other request's priority change is there too, newest first
        var all = await handler.Handle(new ListAuditLogQuery(), CancellationToken.None);
        Assert.Equal(3, all.TotalItems);
        Assert.Equal(otherRequestId, all.Items[0].EntityId);
        Assert.Equal(new AuditChange("Priority", "High", "Medium"), all.Items[0].Changes.Single());

        // Filters by type and by user
        var orders = await handler.Handle(new ListAuditLogQuery { EntityType = AuditLogEntity.EntityTypes.WorkOrder }, CancellationToken.None);
        Assert.Equal(1, orders.TotalItems);
        var nobody = await handler.Handle(new ListAuditLogQuery { UserId = technician.Id + 100 }, CancellationToken.None);
        Assert.Equal(0, nobody.TotalItems);
    }

    [Theory]
    [InlineData("Building", null, false)]
    [InlineData(null, "Archived", false)]
    [InlineData("WorkOrder", "Updated", true)]
    public void Validator_AcceptsOnlyKnownTypesAndActions(string? entityType, string? action, bool valid)
    {
        var result = new ListAuditLogQueryValidator().Validate(new ListAuditLogQuery { EntityType = entityType, Action = action });

        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void Validator_RejectsAnEndDateBeforeTheStartDate()
    {
        var result = new ListAuditLogQueryValidator().Validate(new ListAuditLogQuery
        {
            DateFrom = new DateOnly(2026, 12, 6),
            DateTo = new DateOnly(2026, 12, 1)
        });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ListAuditLogQuery.DateTo));
    }

    private static List<AuditChange> Parse(AuditLogEntity row) =>
        System.Text.Json.JsonSerializer.Deserialize<List<AuditChange>>(row.Changes, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

    private static MaintenanceRequestEntity NewRequest(int buildingId, int reporterId, int statusId) => new()
    {
        TenantId = 1,
        BuildingId = buildingId,
        CreatedByUserId = reporterId,
        PriorityId = 3,
        StatusId = statusId,
        Title = "Leaking pipe",
        Description = "Water under the sink."
    };

    /// <summary>A request in Assigned with its work order, saved with the plain (not audited) save.</summary>
    private static (AppUserEntity Technician, WorkOrderEntity WorkOrder) SeedWorkOrder(DatabaseContext ctx)
    {
        var reporter = TestData.AddUser(ctx, roleId: 3, email: "reporter@test.ba");
        var technician = TestData.AddUser(ctx, roleId: 2, email: "tech@test.ba");
        var building = TestData.AddBuilding(ctx);

        var request = NewRequest(building.Id, reporter.Id, statusId: 2);
        var workOrder = new WorkOrderEntity { TenantId = 1, Request = request, AssignedToUserId = technician.Id, StatusId = 1 };
        ctx.MaintenanceRequests.Add(request);
        ctx.WorkOrders.Add(workOrder);
        ctx.SaveChanges();

        return (technician, workOrder);
    }
}
