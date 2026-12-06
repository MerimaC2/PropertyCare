namespace PropertyCare.Application.Modules.Facilities.AssetTypes.Queries.List;

/// <summary>All asset types for the tenant, unpaged (asset form and asset filter dropdowns).</summary>
public sealed class ListAssetTypesQuery : IRequest<IReadOnlyList<AssetTypeDto>> { }
