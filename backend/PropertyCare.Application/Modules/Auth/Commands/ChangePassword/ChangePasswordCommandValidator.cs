namespace PropertyCare.Application.Modules.Auth.Commands.ChangePassword;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public const int MinLength = 8;
    public const int MaxLength = 100;

    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Current password is required.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(MinLength).WithMessage($"New password must be at least {MinLength} characters long.")
            .MaximumLength(MaxLength).WithMessage($"New password can have at most {MaxLength} characters.")
            .Matches("[A-Z]").WithMessage("New password must contain an uppercase letter.")
            .Matches("[a-z]").WithMessage("New password must contain a lowercase letter.")
            .Matches("[0-9]").WithMessage("New password must contain a digit.")
            .NotEqual(x => x.CurrentPassword).WithMessage("New password must be different from the current one.");

        RuleFor(x => x.ConfirmNewPassword)
            .Equal(x => x.NewPassword).WithMessage("The passwords do not match.");
    }
}
