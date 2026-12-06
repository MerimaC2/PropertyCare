namespace PropertyCare.Application.Modules.Facilities.Units.Queries.ListByBuilding;

/// <summary>All units of a building, unpaged (unit dropdowns on the units and assets screens).</summary>
public sealed class ListUnitsByBuildingQuery : IRequest<IReadOnlyList<UnitDto>>
{
    public int BuildingId { get; set; }
}
