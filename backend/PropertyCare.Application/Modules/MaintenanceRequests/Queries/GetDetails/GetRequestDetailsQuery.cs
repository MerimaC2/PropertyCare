namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.GetDetails;

/// <summary>Full details of one request for whoever may see it (reporter, administrator, technician).</summary>
public sealed class GetRequestDetailsQuery : IRequest<RequestDetailsDto>
{
    public int Id { get; set; }
}
