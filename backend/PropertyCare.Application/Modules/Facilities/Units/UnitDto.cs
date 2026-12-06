namespace PropertyCare.Application.Modules.Facilities.Units;

public sealed class UnitDto
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = null!;
    public string Label { get; set; } = null!;
    public int AssetCount { get; set; }

    /// <summary>Requests in this unit that are not completed or cancelled yet.</summary>
    public int OpenRequestCount { get; set; }
}
