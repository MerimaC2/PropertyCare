using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Commands.AddComment;

public sealed class AddRequestCommentCommandHandler : IRequestHandler<AddRequestCommentCommand, RequestCommentDto>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public AddRequestCommentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public async Task<RequestCommentDto> Handle(AddRequestCommentCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new ForbiddenException("User is not authenticated.");
        var tenantId = _currentUser.TenantId
            ?? throw new ForbiddenException("User has no tenant.");

        // Whoever may see the request may also discuss it.
        if (!await RequestAccess.CanViewAsync(_ctx, _currentUser, request.RequestId, ct))
            throw new NotFoundException("Maintenance request not found.");

        var comment = new RequestCommentEntity
        {
            TenantId = tenantId,
            RequestId = request.RequestId,
            UserId = userId,
            Text = request.Text.Trim()
        };
        _ctx.RequestComments.Add(comment);
        await _ctx.SaveChangesAsync(ct);

        return await RequestCommentQueries
            .ForRequest(_ctx.RequestComments.AsNoTracking(), request.RequestId, userId)
            .SingleAsync(c => c.Id == comment.Id, ct);
    }
}
