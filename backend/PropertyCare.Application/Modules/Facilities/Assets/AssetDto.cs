namespace PropertyCare.Application.Modules.Facilities.Assets;

public sealed class AssetDto
{
    public int Id { get; set; }
    public int UnitId { get; set; }
    public string UnitLabel { get; set; } = null!;
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = null!;
    public string Name { get; set; } = null!;
    public int AssetTypeId { get; set; }
    public string AssetTypeName { get; set; } = null!;

    /// <summary>Requests for this asset that are not completed or cancelled yet.</summary>
    public int OpenRequestCount { get; set; }
}
