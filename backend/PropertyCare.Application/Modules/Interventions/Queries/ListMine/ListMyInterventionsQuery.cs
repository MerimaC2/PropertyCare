using PropertyCare.Application.Common;

namespace PropertyCare.Application.Modules.Interventions.Queries.ListMine;

/// <summary>
/// The current technician's work orders with their logged work, paged and filtered by
/// search term, status and the date range the order was created in.
/// </summary>
public sealed class ListMyInterventionsQuery : BasePagedQuery<InterventionDto>
{
    /// <summary>Matches the request title or the building name.</summary>
    public string? Search { get; set; }

    /// <summary>Work order status code, e.g. IN_PROGRESS.</summary>
    public string? StatusCode { get; set; }

    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
}
