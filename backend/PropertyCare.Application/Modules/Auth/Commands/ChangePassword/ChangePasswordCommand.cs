namespace PropertyCare.Application.Modules.Auth.Commands.ChangePassword;

/// <summary>Changes the signed-in user's password. The current password has to be confirmed.</summary>
public sealed class ChangePasswordCommand : IRequest
{
    public string CurrentPassword { get; set; } = null!;
    public string NewPassword { get; set; } = null!;
    public string ConfirmNewPassword { get; set; } = null!;
}
