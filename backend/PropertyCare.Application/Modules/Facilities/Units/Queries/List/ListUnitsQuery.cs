using PropertyCare.Application.Common;

namespace PropertyCare.Application.Modules.Facilities.Units.Queries.List;

/// <summary>
/// Paged list of units for admin management, with 5 filter parameters:
/// search term, building, asset count range and whether the unit has open requests.
/// </summary>
public sealed class ListUnitsQuery : BasePagedQuery<UnitDto>
{
    /// <summary>Matches the unit label or the building name.</summary>
    public string? Search { get; set; }

    public int? BuildingId { get; set; }

    public int? MinAssetCount { get; set; }
    public int? MaxAssetCount { get; set; }

    /// <summary>True: only units with a request that is not completed or cancelled. False: only units without one.</summary>
    public bool? HasOpenRequests { get; set; }
}
