using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.Interventions.Queries.ListMine;

public sealed class ListMyInterventionsQueryValidator : AbstractValidator<ListMyInterventionsQuery>
{
    private static readonly string[] KnownCodes =
    [
        WorkOrderStatusEntity.Codes.Assigned,
        WorkOrderStatusEntity.Codes.InProgress,
        WorkOrderStatusEntity.Codes.OnHold,
        WorkOrderStatusEntity.Codes.Completed,
        WorkOrderStatusEntity.Codes.Cancelled
    ];

    public ListMyInterventionsQueryValidator()
    {
        RuleFor(x => x.StatusCode)
            .Must(code => KnownCodes.Contains(code))
            .When(x => !string.IsNullOrWhiteSpace(x.StatusCode))
            .WithMessage("Unknown work order status.");

        RuleFor(x => x.DateTo)
            .GreaterThanOrEqualTo(x => x.DateFrom!.Value)
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue)
            .WithMessage("The end date cannot be before the start date.");
    }
}
