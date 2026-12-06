using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.ListComments;

public sealed class ListRequestCommentsQueryHandler
    : IRequestHandler<ListRequestCommentsQuery, IReadOnlyList<RequestCommentDto>>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public ListRequestCommentsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<RequestCommentDto>> Handle(
        ListRequestCommentsQuery request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("User is not authenticated.");

        if (!await RequestAccess.CanViewAsync(_ctx, _currentUser, request.RequestId, ct))
            throw new NotFoundException("Maintenance request not found.");

        return await RequestCommentQueries
            .ForRequest(_ctx.RequestComments.AsNoTracking(), request.RequestId, userId)
            .ToListAsync(ct);
    }
}
