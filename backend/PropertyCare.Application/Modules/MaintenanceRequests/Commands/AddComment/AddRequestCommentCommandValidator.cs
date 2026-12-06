using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Commands.AddComment;

public sealed class AddRequestCommentCommandValidator : AbstractValidator<AddRequestCommentCommand>
{
    public AddRequestCommentCommandValidator()
    {
        RuleFor(x => x.RequestId)
            .GreaterThan(0).WithMessage("Request is required.");

        RuleFor(x => x.Text)
            .Must(text => !string.IsNullOrWhiteSpace(text)).WithMessage("Comment is required.")
            .MaximumLength(RequestCommentEntity.Constraints.TextMaxLength);
    }
}
