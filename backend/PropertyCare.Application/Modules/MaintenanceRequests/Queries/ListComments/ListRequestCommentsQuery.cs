namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListComments;

public sealed class ListRequestCommentsQuery : IRequest<IReadOnlyList<RequestCommentDto>>
{
    public int RequestId { get; set; }
}
