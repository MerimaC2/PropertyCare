using PropertyCare.Application.Common;

namespace PropertyCare.Application.Modules.Facilities.AssetTypes.Queries.ListPaged;

/// <summary>
/// Paged list of asset types for admin management, filtered by search term,
/// default SLA range and whether any asset uses the type.
/// </summary>
public sealed class ListAssetTypesPagedQuery : BasePagedQuery<AssetTypeDto>
{
    /// <summary>Matches the type name.</summary>
    public string? Search { get; set; }

    public int? MinSlaHours { get; set; }
    public int? MaxSlaHours { get; set; }

    /// <summary>True: only types that at least one asset uses. False: only unused types.</summary>
    public bool? InUse { get; set; }
}
