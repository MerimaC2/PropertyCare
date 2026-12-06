using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.WorkOrders.Commands.ChangeStatus;

public sealed class ChangeWorkOrderStatusCommandValidator : AbstractValidator<ChangeWorkOrderStatusCommand>
{
    private static readonly string[] KnownCodes =
    [
        WorkOrderStatusEntity.Codes.Assigned,
        WorkOrderStatusEntity.Codes.InProgress,
        WorkOrderStatusEntity.Codes.OnHold,
        WorkOrderStatusEntity.Codes.Completed,
        WorkOrderStatusEntity.Codes.Cancelled
    ];

    public ChangeWorkOrderStatusCommandValidator()
    {
        RuleFor(x => x.WorkOrderId)
            .GreaterThan(0).WithMessage("Work order is required.");

        RuleFor(x => x.StatusCode)
            .NotEmpty().WithMessage("Status is required.")
            .Must(code => KnownCodes.Contains(code)).WithMessage("Unknown status.");

        RuleFor(x => x.Note)
            .MaximumLength(RequestStatusHistoryEntity.Constraints.NoteMaxLength)
            .When(x => x.Note is not null);
    }
}
