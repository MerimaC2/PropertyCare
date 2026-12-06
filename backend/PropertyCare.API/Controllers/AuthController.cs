using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PropertyCare.API.RateLimiting;
using PropertyCare.Application.Modules.Auth.Commands.ChangePassword;
using PropertyCare.Application.Modules.Auth.Commands.Login;
using PropertyCare.Application.Modules.Auth.Commands.Logout;
using PropertyCare.Application.Modules.Auth.Commands.Refresh;

namespace PropertyCare.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ISender sender) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimiting.LoginPolicy)]
    public async Task<ActionResult<LoginCommandDto>> Login(
        [FromBody] LoginCommand command,
        CancellationToken ct)
    {
        return Ok(await sender.Send(command, ct));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimiting.RefreshPolicy)]
    public async Task<ActionResult<LoginCommandDto>> Refresh(
        [FromBody] RefreshTokenCommand command,
        CancellationToken ct)
    {
        return Ok(await sender.Send(command, ct));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task Logout(
        [FromBody] LogoutCommand command,
        CancellationToken ct)
    {
        await sender.Send(command, ct);
    }

    /// <summary>Changes the signed-in user's password and signs out all of the user's sessions.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting(AuthRateLimiting.ChangePasswordPolicy)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordCommand command,
        CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }
}
