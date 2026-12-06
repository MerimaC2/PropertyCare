using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PropertyCare.Application.Modules.Auth.Commands.ChangePassword;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Tests.Common;

namespace PropertyCare.Tests.Modules;

public class ChangePasswordCommandHandlerTests
{
    private const string OldPassword = "Old12345!";
    private const string NewPassword = "NewPass123";

    private readonly PasswordHasher<AppUserEntity> _hasher = new();

    [Fact]
    public async Task Handle_CorrectCurrentPassword_StoresNewHashAndRevokesOnlyOwnTokens()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var user = AddUser(ctx, "user@test.ba");
        var other = AddUser(ctx, "other@test.ba");
        AddRefreshToken(ctx, user.Id, "a");
        AddRefreshToken(ctx, user.Id, "b");
        AddRefreshToken(ctx, other.Id, "c");

        // Act
        await BuildHandler(ctx, user.Id).Handle(Command(OldPassword, NewPassword), CancellationToken.None);

        // Assert
        var saved = await ctx.Users.SingleAsync(u => u.Id == user.Id);
        Assert.Equal(PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(saved, saved.PasswordHash, NewPassword));
        Assert.Equal(PasswordVerificationResult.Failed, _hasher.VerifyHashedPassword(saved, saved.PasswordHash, OldPassword));

        var tokens = await ctx.RefreshTokens.ToListAsync();
        Assert.All(tokens.Where(t => t.UserId == user.Id), t => Assert.True(t.IsRevoked));
        Assert.False(tokens.Single(t => t.UserId == other.Id).IsRevoked);
    }

    [Fact]
    public async Task Handle_WrongCurrentPassword_ThrowsFieldErrorAndChangesNothing()
    {
        // Arrange
        await using var ctx = TestDbContextFactory.Create();
        var user = AddUser(ctx, "user@test.ba");
        AddRefreshToken(ctx, user.Id, "a");
        var hashBefore = user.PasswordHash;

        // Act
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            BuildHandler(ctx, user.Id).Handle(Command("Wrong1234", NewPassword), CancellationToken.None));

        // Assert
        Assert.Equal(nameof(ChangePasswordCommand.CurrentPassword), Assert.Single(ex.Errors).PropertyName);
        Assert.Equal(hashBefore, (await ctx.Users.SingleAsync(u => u.Id == user.Id)).PasswordHash);
        Assert.False((await ctx.RefreshTokens.SingleAsync()).IsRevoked);
    }

    [Theory]
    [InlineData("Short1", "too short")]
    [InlineData("alllowercase1", "no uppercase")]
    [InlineData("ALLUPPERCASE1", "no lowercase")]
    [InlineData("NoDigitsHere", "no digit")]
    [InlineData(OldPassword, "same as the current one")]
    public void Validator_RejectsWeakOrReusedPassword(string newPassword, string reason)
    {
        var result = new ChangePasswordCommandValidator().Validate(Command(OldPassword, newPassword));

        Assert.False(result.IsValid, reason);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ChangePasswordCommand.NewPassword));
    }

    [Fact]
    public void Validator_RejectsMismatchedConfirmation_AndAcceptsAGoodPassword()
    {
        var mismatch = new ChangePasswordCommand
        {
            CurrentPassword = OldPassword, NewPassword = NewPassword, ConfirmNewPassword = "NewPass124"
        };

        Assert.Contains(new ChangePasswordCommandValidator().Validate(mismatch).Errors,
            e => e.PropertyName == nameof(ChangePasswordCommand.ConfirmNewPassword));
        Assert.True(new ChangePasswordCommandValidator().Validate(Command(OldPassword, NewPassword)).IsValid);
    }

    private static ChangePasswordCommand Command(string current, string newPassword) => new()
    {
        CurrentPassword = current,
        NewPassword = newPassword,
        ConfirmNewPassword = newPassword
    };

    private ChangePasswordCommandHandler BuildHandler(DatabaseContext ctx, int userId) => new(
        ctx,
        new FakeCurrentUser { UserId = userId, TenantId = 1 },
        _hasher,
        TimeProvider.System,
        NullLogger<ChangePasswordCommandHandler>.Instance);

    private AppUserEntity AddUser(DatabaseContext ctx, string email)
    {
        var user = TestData.AddUser(ctx, roleId: 3, email: email);
        user.PasswordHash = _hasher.HashPassword(user, OldPassword);
        ctx.SaveChanges();
        return user;
    }

    private static void AddRefreshToken(DatabaseContext ctx, int userId, string hash)
    {
        ctx.RefreshTokens.Add(new RefreshTokenEntity
        {
            UserId = userId,
            TokenHash = hash,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
        });
        ctx.SaveChanges();
    }
}
