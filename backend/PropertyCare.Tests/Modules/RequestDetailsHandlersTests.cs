using Microsoft.EntityFrameworkCore;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Modules.MaintenanceRequests.Commands.AddComment;
using PropertyCare.Application.Modules.MaintenanceRequests.Queries.GetDetails;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class RequestDetailsHandlersTests
{
    [Fact]
    public async Task GetDetails_Reporter_SeesOwnRequestWithHistoryAndWorkOrderNote()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var data = Seed(ctx);
        var handler = new GetRequestDetailsQueryHandler(ctx, AsUser(data.Reporter));

        // Act
        var details = await handler.Handle(new GetRequestDetailsQuery { Id = data.Request.Id }, CancellationToken.None);

        // Assert
        Assert.Equal("Water under the sink.", details.Description);
        Assert.Equal("Bring a new valve.", details.WorkOrder?.Note);
        Assert.Equal(2, details.History.Count);
        Assert.Equal("Assigned", details.History[1].ToStatusName);
    }

    [Fact]
    public async Task GetDetails_AssignedTechnicianAndAdmin_CanSeeTheRequest()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var data = Seed(ctx);

        // Act
        var asTechnician = await new GetRequestDetailsQueryHandler(ctx, AsUser(data.Technician))
            .Handle(new GetRequestDetailsQuery { Id = data.Request.Id }, CancellationToken.None);
        var asAdmin = await new GetRequestDetailsQueryHandler(ctx, AsUser(data.Admin))
            .Handle(new GetRequestDetailsQuery { Id = data.Request.Id }, CancellationToken.None);

        // Assert
        Assert.Equal(data.Request.Id, asTechnician.Id);
        Assert.Equal(data.Request.Id, asAdmin.Id);
    }

    [Fact]
    public async Task GetDetails_WorkLogs_ShownToStaffWithIsMineOnlyForTheAssignedTechnician()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var data = Seed(ctx);
        var workOrder = ctx.WorkOrders.Single();
        ctx.WorkLogs.AddRange(
            new WorkLogEntity
            {
                TenantId = 1, WorkOrderId = workOrder.Id, Note = "Closed the main valve.", MinutesSpent = 15,
                CreatedAtUtc = DateTime.UtcNow.AddMinutes(-3)
            },
            new WorkLogEntity
            {
                TenantId = 1, WorkOrderId = workOrder.Id, Note = "Replaced the pipe.", MinutesSpent = 45,
                CreatedAtUtc = DateTime.UtcNow.AddMinutes(-1)
            });
        ctx.SaveChanges();
        var query = new GetRequestDetailsQuery { Id = data.Request.Id };

        // Act
        var asTechnician = await new GetRequestDetailsQueryHandler(ctx, AsUser(data.Technician)).Handle(query, CancellationToken.None);
        var asAdmin = await new GetRequestDetailsQueryHandler(ctx, AsUser(data.Admin)).Handle(query, CancellationToken.None);
        var asReporter = await new GetRequestDetailsQueryHandler(ctx, AsUser(data.Reporter)).Handle(query, CancellationToken.None);

        // Assert
        Assert.True(asTechnician.WorkOrder!.IsMine);
        Assert.False(asTechnician.WorkOrder.StatusIsTerminal);
        Assert.Equal(["Replaced the pipe.", "Closed the main valve."], asTechnician.WorkOrder.Logs.Select(l => l.Note));
        Assert.Equal(60, asTechnician.WorkOrder.TotalMinutes);

        Assert.False(asAdmin.WorkOrder!.IsMine);
        Assert.Equal(2, asAdmin.WorkOrder.Logs.Count);

        Assert.False(asReporter.WorkOrder!.IsMine);
        Assert.Empty(asReporter.WorkOrder.Logs);
        Assert.Equal(60, asReporter.WorkOrder.TotalMinutes);
    }

    [Fact]
    public async Task GetDetails_OtherReporterOtherTechnicianOrOtherTenantAdmin_ThrowsNotFound()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var data = Seed(ctx);
        var otherReporter = TestData.AddUser(ctx, roleId: 3, email: "other.reporter@test.ba");
        var otherTechnician = TestData.AddUser(ctx, roleId: 2, email: "other.tech@test.ba");
        var otherTenantAdmin = new FakeCurrentUser
        {
            UserId = 999,
            TenantId = 2,
            Role = UserRoleEntity.Names.Administrator
        };
        var query = new GetRequestDetailsQuery { Id = data.Request.Id };

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(() =>
            new GetRequestDetailsQueryHandler(ctx, AsUser(otherReporter)).Handle(query, CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            new GetRequestDetailsQueryHandler(ctx, AsUser(otherTechnician)).Handle(query, CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            new GetRequestDetailsQueryHandler(ctx, otherTenantAdmin).Handle(query, CancellationToken.None));
    }

    [Fact]
    public async Task AddComment_AssignedTechnician_SavesCommentAndOtherReporterCannot()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var data = Seed(ctx);
        var otherReporter = TestData.AddUser(ctx, roleId: 3, email: "other.reporter@test.ba");

        // Act
        var comment = await new AddRequestCommentCommandHandler(ctx, AsUser(data.Technician))
            .Handle(new AddRequestCommentCommand { RequestId = data.Request.Id, Text = "  On my way.  " },
                CancellationToken.None);

        // Assert
        Assert.Equal("On my way.", comment.Text);
        Assert.Equal(UserRoleEntity.Names.Technician, comment.AuthorRole);
        Assert.True(comment.IsMine);
        Assert.Equal(1, await ctx.RequestComments.CountAsync());

        await Assert.ThrowsAsync<NotFoundException>(() =>
            new AddRequestCommentCommandHandler(ctx, AsUser(otherReporter))
                .Handle(new AddRequestCommentCommand { RequestId = data.Request.Id, Text = "Hi" },
                    CancellationToken.None));
    }

    private static FakeCurrentUser AsUser(AppUserEntity user) => new()
    {
        UserId = user.Id,
        TenantId = user.TenantId,
        Role = user.RoleId switch
        {
            1 => UserRoleEntity.Names.Administrator,
            2 => UserRoleEntity.Names.Technician,
            _ => UserRoleEntity.Names.Reporter
        }
    };

    private sealed record SeedData(
        AppUserEntity Admin, AppUserEntity Reporter, AppUserEntity Technician, MaintenanceRequestEntity Request);

    private static SeedData Seed(DatabaseContext ctx)
    {
        var admin = TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
        var reporter = TestData.AddUser(ctx, roleId: 3, email: "reporter@test.ba");
        var technician = TestData.AddUser(ctx, roleId: 2, email: "tech@test.ba");
        var building = TestData.AddBuilding(ctx);

        var request = new MaintenanceRequestEntity
        {
            TenantId = 1,
            BuildingId = building.Id,
            CreatedByUserId = reporter.Id,
            PriorityId = 3,
            StatusId = 2, // ASSIGNED
            Title = "Leaking pipe",
            Description = "Water under the sink."
        };
        request.StatusHistory.Add(new RequestStatusHistoryEntity
        {
            ToStatusId = 1, ChangedByUserId = reporter.Id, Note = "Request created.",
            CreatedAtUtc = DateTime.UtcNow.AddMinutes(-10)
        });
        request.StatusHistory.Add(new RequestStatusHistoryEntity
        {
            FromStatusId = 1, ToStatusId = 2, ChangedByUserId = admin.Id, Note = "Assigned.",
            CreatedAtUtc = DateTime.UtcNow.AddMinutes(-5)
        });
        ctx.MaintenanceRequests.Add(request);
        ctx.WorkOrders.Add(new WorkOrderEntity
        {
            TenantId = 1,
            Request = request,
            AssignedToUserId = technician.Id,
            StatusId = 1,
            Note = "Bring a new valve."
        });
        ctx.SaveChanges();

        return new SeedData(admin, reporter, technician, request);
    }
}
