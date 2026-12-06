using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.MaintenanceRequests;

/// <summary>A comment on a maintenance request, with the author's name and role.</summary>
public sealed class RequestCommentDto
{
    public int Id { get; set; }
    public string Text { get; set; } = null!;
    public string AuthorName { get; set; } = null!;
    public string AuthorRole { get; set; } = null!;
    public bool IsMine { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

internal static class RequestCommentQueries
{
    /// <summary>Comments of one request, oldest first, projected for <paramref name="currentUserId"/>.</summary>
    public static IQueryable<RequestCommentDto> ForRequest(
        IQueryable<RequestCommentEntity> comments, int requestId, int currentUserId)
        => comments
            .Where(c => c.RequestId == requestId && !c.IsDeleted)
            .OrderBy(c => c.CreatedAtUtc)
            .Select(c => new RequestCommentDto
            {
                Id = c.Id,
                Text = c.Text,
                AuthorName = c.User.FirstName + " " + c.User.LastName,
                AuthorRole = c.User.Role.Name,
                IsMine = c.UserId == currentUserId,
                CreatedAtUtc = c.CreatedAtUtc
            });
}
