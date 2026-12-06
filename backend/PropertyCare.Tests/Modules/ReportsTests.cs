using System.Text;
using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Application.Modules.Reports;
using PropertyCare.Application.Modules.Reports.Queries.InterventionsReport;
using PropertyCare.Application.Modules.Reports.Queries.WorkOrderReport;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Infrastructure.Reports;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class ReportsTests
{
    // Seeded work order statuses: 1 ASSIGNED, 2 IN_PROGRESS, 3 ON_HOLD, 4 COMPLETED, 5 CANCELLED.
    private const int Assigned = 1;
    private const int Completed = 4;

    [Fact]
    public async Task InterventionsReport_FiltersByDateBuildingAndStatus_AndCountsTotals()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var (reporter, tech) = AddPeople(ctx);
        var north = TestData.AddBuilding(ctx, "North");
        var south = TestData.AddBuilding(ctx, "South");

        var inRange = AddWorkOrder(ctx, north.Id, reporter.Id, tech.Id, Completed, new DateTime(2026, 11, 10, 9, 0, 0));
        AddLog(ctx, inRange, 30);
        AddLog(ctx, inRange, 45);
        var lastDay = AddWorkOrder(ctx, north.Id, reporter.Id, tech.Id, Completed, new DateTime(2026, 11, 30, 23, 30, 0));
        AddLog(ctx, lastDay, 15);
        AddWorkOrder(ctx, north.Id, reporter.Id, tech.Id, Assigned, new DateTime(2026, 11, 12));   // other status
        AddWorkOrder(ctx, south.Id, reporter.Id, tech.Id, Completed, new DateTime(2026, 11, 12));  // other building
        AddWorkOrder(ctx, north.Id, reporter.Id, tech.Id, Completed, new DateTime(2026, 12, 1));   // day after the range

        var renderer = new CapturingRenderer();

        // Act
        var file = await Handler(ctx, renderer).Handle(new InterventionsReportQuery
        {
            DateFrom = new DateOnly(2026, 11, 1),
            DateTo = new DateOnly(2026, 11, 30),
            BuildingId = north.Id,
            StatusCode = WorkOrderStatusEntity.Codes.Completed
        }, CancellationToken.None);

        // Assert
        var data = renderer.Interventions!;
        Assert.Equal([inRange.Id, lastDay.Id], data.Rows.Select(r => r.WorkOrderId));
        Assert.Equal(2, data.TotalCount);
        Assert.Equal(90, data.TotalMinutes);
        Assert.Equal(75, data.Rows[0].TotalMinutes);
        Assert.Equal("North", data.BuildingFilter);
        Assert.Equal("Completed", data.StatusFilter);
        Assert.Equal("interventions_2026-11-01_2026-11-30.pdf", file.FileName);
        Assert.Equal(ReportFile.PdfContentType, file.ContentType);
    }

    [Fact]
    public async Task InterventionsReport_UnknownBuilding_IsNotFound()
    {
        await using var ctx = TestDbContextFactory.Create();

        await Assert.ThrowsAsync<NotFoundException>(() => Handler(ctx, new CapturingRenderer()).Handle(
            new InterventionsReportQuery
            {
                DateFrom = new DateOnly(2026, 11, 1),
                DateTo = new DateOnly(2026, 11, 30),
                BuildingId = 999
            },
            CancellationToken.None));
    }

    [Theory]
    [InlineData(null, "2026-11-30", "missing start")]
    [InlineData("2026-11-30", "2026-11-01", "end before start")]
    [InlineData("2025-01-01", "2026-11-30", "range over a year")]
    public void Validator_RejectsBadRanges(string? from, string? to, string reason)
    {
        var query = new InterventionsReportQuery
        {
            DateFrom = from is null ? null : DateOnly.Parse(from),
            DateTo = to is null ? null : DateOnly.Parse(to)
        };

        Assert.False(new InterventionsReportQueryValidator().Validate(query).IsValid, reason);
    }

    [Fact]
    public void Validator_RejectsUnknownStatus_AndAcceptsAFullYear()
    {
        var validator = new InterventionsReportQueryValidator();

        Assert.False(validator.Validate(new InterventionsReportQuery
        {
            DateFrom = new DateOnly(2026, 1, 1), DateTo = new DateOnly(2026, 1, 31), StatusCode = "DONE"
        }).IsValid);

        Assert.True(validator.Validate(new InterventionsReportQuery
        {
            DateFrom = new DateOnly(2026, 1, 1), DateTo = new DateOnly(2026, 12, 31)
        }).IsValid);
    }

    [Fact]
    public async Task WorkOrderReport_TechnicianGetsOwn_ButNotSomeoneElses()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var (reporter, tech) = AddPeople(ctx);
        var otherTech = TestData.AddUser(ctx, roleId: 2, email: "tech2@test.ba");
        var building = TestData.AddBuilding(ctx);
        var own = AddWorkOrder(ctx, building.Id, reporter.Id, tech.Id, Assigned, DateTime.UtcNow);
        AddLog(ctx, own, 20);
        var foreign = AddWorkOrder(ctx, building.Id, reporter.Id, otherTech.Id, Assigned, DateTime.UtcNow);

        var renderer = new CapturingRenderer();
        var asTechnician = new FakeCurrentUser { UserId = tech.Id, Role = UserRoleEntity.Names.Technician };

        // Act
        var file = await WorkOrderHandler(ctx, renderer, asTechnician)
            .Handle(new WorkOrderReportQuery { Id = own.Id }, CancellationToken.None);

        // Assert
        Assert.Equal($"work-order-{own.Id}.pdf", file.FileName);
        Assert.Equal(20, renderer.WorkOrder!.TotalMinutes);
        Assert.Single(renderer.WorkOrder.Logs);
        await Assert.ThrowsAsync<NotFoundException>(() => WorkOrderHandler(ctx, renderer, asTechnician)
            .Handle(new WorkOrderReportQuery { Id = foreign.Id }, CancellationToken.None));
    }

    [Fact]
    public async Task WorkOrderReport_AdministratorGetsAnyWorkOrderOfTheTenant()
    {
        await using var ctx = TestDbContextFactory.Create();
        var (reporter, tech) = AddPeople(ctx);
        var admin = TestData.AddUser(ctx, roleId: 1, email: "admin@test.ba");
        var workOrder = AddWorkOrder(ctx, TestData.AddBuilding(ctx).Id, reporter.Id, tech.Id, Assigned, DateTime.UtcNow);

        var renderer = new CapturingRenderer();
        await WorkOrderHandler(ctx, renderer, new FakeCurrentUser { UserId = admin.Id, Role = UserRoleEntity.Names.Administrator })
            .Handle(new WorkOrderReportQuery { Id = workOrder.Id }, CancellationToken.None);

        Assert.Equal(workOrder.Id, renderer.WorkOrder!.WorkOrderId);
        Assert.Equal("Broken AC", renderer.WorkOrder.RequestTitle);
    }

    [Fact]
    public void QuestPdfRenderer_ProducesAPdf_EvenWithNoRows()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var renderer = new QuestPdfReportRenderer(new ReportOptions());

        var bytes = renderer.RenderInterventions(new InterventionsReportData
        {
            TenantName = "Test tenant",
            DateFrom = new DateOnly(2026, 11, 1),
            DateTo = new DateOnly(2026, 11, 30),
            BuildingFilter = "All buildings",
            StatusFilter = "All statuses",
            GeneratedAtUtc = DateTime.UtcNow
        });

        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private static InterventionsReportQueryHandler Handler(DatabaseContext ctx, IReportPdfRenderer renderer) =>
        new(ctx, new FakeCurrentUser { UserId = 1, Role = UserRoleEntity.Names.Administrator }, renderer, TimeProvider.System);

    private static WorkOrderReportQueryHandler WorkOrderHandler(
        DatabaseContext ctx, IReportPdfRenderer renderer, FakeCurrentUser user) =>
        new(ctx, user, renderer, TimeProvider.System);

    private static (AppUserEntity Reporter, AppUserEntity Technician) AddPeople(DatabaseContext ctx) =>
        (TestData.AddUser(ctx, roleId: 3, email: "rep@test.ba"), TestData.AddUser(ctx, roleId: 2, email: "tech@test.ba"));

    private static WorkOrderEntity AddWorkOrder(
        DatabaseContext ctx, int buildingId, int reporterId, int technicianId, int statusId, DateTime createdAtUtc)
    {
        var request = new MaintenanceRequestEntity
        {
            TenantId = 1,
            BuildingId = buildingId,
            CreatedByUserId = reporterId,
            PriorityId = 2,
            StatusId = 2,
            Title = "Broken AC",
            Description = "AC not working"
        };
        ctx.MaintenanceRequests.Add(request);
        ctx.SaveChanges();

        var workOrder = new WorkOrderEntity
        {
            TenantId = 1,
            RequestId = request.Id,
            AssignedToUserId = technicianId,
            StatusId = statusId,
            CreatedAtUtc = createdAtUtc
        };
        ctx.WorkOrders.Add(workOrder);
        ctx.SaveChanges();
        return workOrder;
    }

    private static void AddLog(DatabaseContext ctx, WorkOrderEntity workOrder, int minutes)
    {
        ctx.WorkLogs.Add(new WorkLogEntity { TenantId = 1, WorkOrderId = workOrder.Id, Note = "Work", MinutesSpent = minutes });
        ctx.SaveChanges();
    }

    /// <summary>Keeps the data the handler passed instead of drawing a PDF.</summary>
    private sealed class CapturingRenderer : IReportPdfRenderer
    {
        public InterventionsReportData? Interventions { get; private set; }
        public WorkOrderReportData? WorkOrder { get; private set; }

        public byte[] RenderInterventions(InterventionsReportData data)
        {
            Interventions = data;
            return [1];
        }

        public byte[] RenderWorkOrder(WorkOrderReportData data)
        {
            WorkOrder = data;
            return [1];
        }
    }
}
