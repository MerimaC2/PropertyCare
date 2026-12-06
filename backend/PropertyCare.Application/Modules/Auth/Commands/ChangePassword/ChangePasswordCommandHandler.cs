using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using PropertyCare.Application.Abstractions;
using PropertyCare.Application.Common.Exceptions;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.Application.Modules.Auth.Commands.ChangePassword;

public sealed class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand>
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;
    private readonly IPasswordHasher<AppUserEntity> _hasher;
    private readonly TimeProvider _clock;
    private readonly ILogger<ChangePasswordCommandHandler> _logger;

    public ChangePasswordCommandHandler(
        IAppDbContext ctx,
        IAppCurrentUser currentUser,
        IPasswordHasher<AppUserEntity> hasher,
        TimeProvider clock,
        ILogger<ChangePasswordCommandHandler> logger)
    {
        _ctx = ctx;
        _currentUser = currentUser;
        _hasher = hasher;
        _clock = clock;
        _logger = logger;
    }

    public async Task Handle(ChangePasswordCommand request, CancellationToken ct)
    {
        var userId = _currentUser.UserId
            ?? throw new UnauthorizedException("User is not authenticated.");

        var user = await _ctx.Users
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted && u.IsActive, ct)
            ?? throw new UnauthorizedException("User is not authenticated.");

        var check = _hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
        if (check == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning("Password change rejected: wrong current password for account {UserId}.", user.Id);

            // A field error (400), not 401: the user is signed in, only the confirmation is wrong.
            // A 401 would make the frontend think the session expired.
            throw new ValidationException(
                [new ValidationFailure(nameof(request.CurrentPassword), "The current password is not correct.")]);
        }

        user.PasswordHash = _hasher.HashPassword(user, request.NewPassword);

        // Sign out every session: a stolen refresh token stops working once the owner changes the password.
        var now = _clock.GetUtcNow().UtcDateTime;
        var activeTokens = await _ctx.RefreshTokens
            .Where(t => t.UserId == user.Id && !t.IsRevoked && !t.IsDeleted)
            .ToListAsync(ct);
        foreach (var token in activeTokens)
        {
            token.IsRevoked = true;
            token.RevokedAtUtc = now;
        }

        await _ctx.SaveChangesAsync(ct);
        _logger.LogInformation(
            "Account {UserId} changed its password; {Count} refresh tokens revoked.", user.Id, activeTokens.Count);
    }
}
