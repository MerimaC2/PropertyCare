using PropertyCare.Application.Common;
using PropertyCare.Application.Modules.Facilities.Assets.Queries.List;
using PropertyCare.Application.Modules.Facilities.AssetTypes.Queries.ListPaged;
using PropertyCare.Application.Modules.Facilities.Units.Queries.List;
using PropertyCare.Application.Modules.Interventions.Queries.ListMine;
using PropertyCare.Domain.Entities.Facilities;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class ListPagingAndFiltersTests
{
    private static readonly FakeCurrentUser Admin = new() { UserId = 1, TenantId = 1 };

    [Fact]
    public async Task ListUnits_FiltersByBuildingAssetCountAndOpenRequests_AndHidesOtherTenants()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var data = Seed(ctx);
        var handler = new ListUnitsQueryHandler(ctx, Admin);

        // Act
        var all = await handler.Handle(new ListUnitsQuery(), CancellationToken.None);
        var inNorth = await handler.Handle(new ListUnitsQuery { BuildingId = data.North.Id }, CancellationToken.None);
        var withTwoOrMoreAssets = await handler.Handle(new ListUnitsQuery { MinAssetCount = 2 }, CancellationToken.None);
        var withOpenRequests = await handler.Handle(new ListUnitsQuery { HasOpenRequests = true }, CancellationToken.None);
        var searchedByBuilding = await handler.Handle(new ListUnitsQuery { Search = "South" }, CancellationToken.None);

        // Assert
        Assert.Equal(3, all.TotalItems); // the other tenant's unit is not counted
        Assert.Equal(["Office 1", "Office 2"], inNorth.Items.Select(u => u.Label));
        Assert.Equal("Office 1", Assert.Single(withTwoOrMoreAssets.Items).Label);

        // Office 1 has an open request; Office 2 only has a completed one.
        var open = Assert.Single(withOpenRequests.Items);
        Assert.Equal("Office 1", open.Label);
        Assert.Equal(1, open.OpenRequestCount);
        Assert.Equal("Lobby", Assert.Single(searchedByBuilding.Items).Label);
    }

    [Fact]
    public async Task ListUnits_SecondPage_ReturnsTheRestWithTotals()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        Seed(ctx);
        var handler = new ListUnitsQueryHandler(ctx, Admin);

        // Act
        var page = await handler.Handle(
            new ListUnitsQuery { Paging = new PageRequest { Page = 2, PageSize = 2 } }, CancellationToken.None);

        // Assert
        Assert.Equal(3, page.TotalItems);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(2, page.CurrentPage);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task ListAssets_FiltersByTypeUnitBuildingAndOpenRequests()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var data = Seed(ctx);
        var handler = new ListAssetsQueryHandler(ctx, Admin);

        // Act
        var hvac = await handler.Handle(new ListAssetsQuery { AssetTypeId = data.Hvac.Id }, CancellationToken.None);
        var inOffice1 = await handler.Handle(new ListAssetsQuery { UnitId = data.Office1.Id }, CancellationToken.None);
        var inSouth = await handler.Handle(new ListAssetsQuery { BuildingId = data.South.Id }, CancellationToken.None);
        var withoutOpenRequests = await handler.Handle(new ListAssetsQuery { HasOpenRequests = false }, CancellationToken.None);

        // Assert
        Assert.Equal(["AC unit", "Boiler"], hvac.Items.Select(a => a.Name).OrderBy(n => n));
        Assert.Equal(2, inOffice1.TotalItems);
        Assert.Equal("Elevator", Assert.Single(inSouth.Items).Name);
        Assert.Equal("North", inOffice1.Items[0].BuildingName);

        // Only the AC unit has an open request.
        Assert.DoesNotContain(withoutOpenRequests.Items, a => a.Name == "AC unit");
        Assert.Equal(2, withoutOpenRequests.TotalItems);
    }

    [Fact]
    public async Task ListAssetTypes_SlaRangeLeavesOutTypesWithoutSla_AndInUseFilters()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        Seed(ctx);
        var handler = new ListAssetTypesPagedQueryHandler(ctx, Admin);

        // Act
        // The static seed already has five asset types, so the search keeps the test to its own ones.
        var slaUpTo24 = await handler.Handle(
            new ListAssetTypesPagedQuery { Search = "Test", MaxSlaHours = 24 }, CancellationToken.None);
        var unused = await handler.Handle(
            new ListAssetTypesPagedQuery { Search = "Test", InUse = false }, CancellationToken.None);

        // Assert
        Assert.Equal("Test HVAC", Assert.Single(slaUpTo24.Items).Name); // Lifts has 48 h, Furniture has none
        Assert.Equal("Test Furniture", Assert.Single(unused.Items).Name);
    }

    [Fact]
    public async Task ListMyInterventions_FiltersByStatusSearchAndDate_AndShowsOnlyOwnOrders()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var technician = TestData.AddUser(ctx, roleId: 2, email: "tech@test.ba");
        var otherTechnician = TestData.AddUser(ctx, roleId: 2, email: "other.tech@test.ba");
        var reporter = TestData.AddUser(ctx, roleId: 3, email: "reporter@test.ba");
        var building = TestData.AddBuilding(ctx, "North");
        AddWorkOrder(ctx, building.Id, reporter.Id, technician.Id, "Broken AC", statusId: 2, createdUtc: new DateTime(2026, 12, 1, 9, 0, 0));
        AddWorkOrder(ctx, building.Id, reporter.Id, technician.Id, "Leaking pipe", statusId: 4, createdUtc: new DateTime(2026, 12, 3, 23, 30, 0));
        AddWorkOrder(ctx, building.Id, reporter.Id, otherTechnician.Id, "Broken door", statusId: 2, createdUtc: new DateTime(2026, 12, 2, 9, 0, 0));
        var handler = new ListMyInterventionsQueryHandler(ctx, new FakeCurrentUser { UserId = technician.Id, TenantId = 1 });

        // Act
        var all = await handler.Handle(new ListMyInterventionsQuery(), CancellationToken.None);
        var inProgress = await handler.Handle(new ListMyInterventionsQuery { StatusCode = "IN_PROGRESS" }, CancellationToken.None);
        var searched = await handler.Handle(new ListMyInterventionsQuery { Search = "pipe" }, CancellationToken.None);
        var onDec3 = await handler.Handle(
            new ListMyInterventionsQuery { DateFrom = new DateOnly(2026, 12, 3), DateTo = new DateOnly(2026, 12, 3) },
            CancellationToken.None);

        // Assert
        Assert.Equal(2, all.TotalItems); // the other technician's order is not listed
        var started = Assert.Single(inProgress.Items);
        Assert.Equal("Broken AC", started.RequestTitle);
        Assert.Equal(["ON_HOLD", "COMPLETED"], started.NextStatusCodes);
        Assert.Equal("Leaking pipe", Assert.Single(searched.Items).RequestTitle);
        Assert.Equal("Leaking pipe", Assert.Single(onDec3.Items).RequestTitle); // 23:30 still counts as that day
    }

    [Fact]
    public void Validators_RejectInvertedRangesAndUnknownStatus()
    {
        Assert.False(new ListUnitsQueryValidator().Validate(new ListUnitsQuery { MinAssetCount = 5, MaxAssetCount = 2 }).IsValid);
        Assert.False(new ListUnitsQueryValidator().Validate(new ListUnitsQuery { MinAssetCount = -1 }).IsValid);
        Assert.False(new ListAssetTypesPagedQueryValidator().Validate(new ListAssetTypesPagedQuery { MinSlaHours = 48, MaxSlaHours = 24 }).IsValid);
        Assert.False(new ListMyInterventionsQueryValidator().Validate(new ListMyInterventionsQuery { StatusCode = "DONE" }).IsValid);
        Assert.False(new ListMyInterventionsQueryValidator().Validate(new ListMyInterventionsQuery
        {
            DateFrom = new DateOnly(2026, 12, 5),
            DateTo = new DateOnly(2026, 12, 1)
        }).IsValid);
        Assert.True(new ListMyInterventionsQueryValidator().Validate(new ListMyInterventionsQuery { StatusCode = "ON_HOLD" }).IsValid);
    }

    private sealed record SeedData(
        BuildingEntity North, BuildingEntity South, UnitEntity Office1, AssetTypeEntity Hvac);

    /// <summary>
    /// Tenant 1: North (Office 1 with AC unit + Boiler, Office 2) and South (Lobby with Elevator).
    /// Asset types Test HVAC (24 h), Test Lifts (48 h), Test Furniture (no SLA, unused).
    /// An open request on the AC unit in Office 1, a completed one in Office 2.
    /// Tenant 2 has one unit that must never show up.
    /// </summary>
    private static SeedData Seed(DatabaseContext ctx)
    {
        var reporter = TestData.AddUser(ctx, roleId: 3, email: "reporter@test.ba");
        var north = TestData.AddBuilding(ctx, "North");
        var south = TestData.AddBuilding(ctx, "South");
        var otherTenantBuilding = TestData.AddBuilding(ctx, "Other", tenantId: 2);

        var hvac = new AssetTypeEntity { TenantId = 1, Name = "Test HVAC", DefaultSlaHours = 24 };
        var lifts = new AssetTypeEntity { TenantId = 1, Name = "Test Lifts", DefaultSlaHours = 48 };
        var furniture = new AssetTypeEntity { TenantId = 1, Name = "Test Furniture" };
        ctx.AssetTypes.AddRange(hvac, lifts, furniture);

        var office1 = new UnitEntity { TenantId = 1, BuildingId = north.Id, Label = "Office 1" };
        var office2 = new UnitEntity { TenantId = 1, BuildingId = north.Id, Label = "Office 2" };
        var lobby = new UnitEntity { TenantId = 1, BuildingId = south.Id, Label = "Lobby" };
        var otherTenantUnit = new UnitEntity { TenantId = 2, BuildingId = otherTenantBuilding.Id, Label = "Office 1" };
        ctx.Units.AddRange(office1, office2, lobby, otherTenantUnit);
        ctx.SaveChanges();

        var acUnit = new AssetEntity { TenantId = 1, UnitId = office1.Id, AssetTypeId = hvac.Id, Name = "AC unit" };
        ctx.Assets.AddRange(
            acUnit,
            new AssetEntity { TenantId = 1, UnitId = office1.Id, AssetTypeId = hvac.Id, Name = "Boiler" },
            new AssetEntity { TenantId = 1, UnitId = lobby.Id, AssetTypeId = lifts.Id, Name = "Elevator" });
        ctx.SaveChanges();

        ctx.MaintenanceRequests.AddRange(
            new MaintenanceRequestEntity
            {
                TenantId = 1, BuildingId = north.Id, UnitId = office1.Id, AssetId = acUnit.Id,
                CreatedByUserId = reporter.Id, PriorityId = 2, StatusId = 1, // NEW
                Title = "AC leaking", Description = "Water on the floor."
            },
            new MaintenanceRequestEntity
            {
                TenantId = 1, BuildingId = north.Id, UnitId = office2.Id,
                CreatedByUserId = reporter.Id, PriorityId = 2, StatusId = 5, // COMPLETED
                Title = "Light out", Description = "Replaced already."
            });
        ctx.SaveChanges();

        return new SeedData(north, south, office1, hvac);
    }

    private static void AddWorkOrder(
        DatabaseContext ctx, int buildingId, int reporterId, int technicianId,
        string title, int statusId, DateTime createdUtc)
    {
        var request = new MaintenanceRequestEntity
        {
            TenantId = 1, BuildingId = buildingId, CreatedByUserId = reporterId,
            PriorityId = 2, StatusId = 2, Title = title, Description = title
        };
        ctx.MaintenanceRequests.Add(request);
        ctx.SaveChanges();

        ctx.WorkOrders.Add(new WorkOrderEntity
        {
            TenantId = 1,
            RequestId = request.Id,
            AssignedToUserId = technicianId,
            StatusId = statusId,
            CreatedAtUtc = createdUtc
        });
        ctx.SaveChanges();
    }
}
