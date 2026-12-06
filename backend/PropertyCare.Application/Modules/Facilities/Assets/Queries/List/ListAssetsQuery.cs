using PropertyCare.Application.Common;

namespace PropertyCare.Application.Modules.Facilities.Assets.Queries.List;

/// <summary>
/// Paged list of assets for admin management, with 5 filter parameters:
/// search term, building, unit, asset type and whether the asset has open requests.
/// </summary>
public sealed class ListAssetsQuery : BasePagedQuery<AssetDto>
{
    /// <summary>Matches the asset name.</summary>
    public string? Search { get; set; }

    public int? BuildingId { get; set; }
    public int? UnitId { get; set; }
    public int? AssetTypeId { get; set; }

    /// <summary>True: only assets with a request that is not completed or cancelled. False: only assets without one.</summary>
    public bool? HasOpenRequests { get; set; }
}
