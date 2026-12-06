namespace PropertyCare.Application.Modules.MaintenanceRequests.Commands.AddComment;

/// <summary>Adds a comment to a request the current user may see; returns the new comment.</summary>
public sealed class AddRequestCommentCommand : IRequest<RequestCommentDto>
{
    public int RequestId { get; set; }
    public string Text { get; set; } = null!;
}
