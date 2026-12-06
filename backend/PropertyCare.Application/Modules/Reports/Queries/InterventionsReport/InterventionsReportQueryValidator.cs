using PropertyCare.Domain.Entities.Maintenance;

namespace PropertyCare.Application.Modules.Reports.Queries.InterventionsReport;

public sealed class InterventionsReportQueryValidator : AbstractValidator<InterventionsReportQuery>
{
    /// <summary>A longer range would make a PDF nobody reads; a year covers the usual yearly report.</summary>
    public const int MaxRangeDays = 366;

    private static readonly string[] KnownCodes =
    [
        WorkOrderStatusEntity.Codes.Assigned,
        WorkOrderStatusEntity.Codes.InProgress,
        WorkOrderStatusEntity.Codes.OnHold,
        WorkOrderStatusEntity.Codes.Completed,
        WorkOrderStatusEntity.Codes.Cancelled
    ];

    public InterventionsReportQueryValidator()
    {
        RuleFor(x => x.DateFrom).NotNull().WithMessage("Start date is required.");
        RuleFor(x => x.DateTo).NotNull().WithMessage("End date is required.");

        RuleFor(x => x.DateTo)
            .GreaterThanOrEqualTo(x => x.DateFrom!.Value)
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue)
            .WithMessage("The end date cannot be before the start date.");

        RuleFor(x => x.DateTo)
            .Must((query, dateTo) => dateTo!.Value.DayNumber - query.DateFrom!.Value.DayNumber < MaxRangeDays)
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue && x.DateTo >= x.DateFrom)
            .WithMessage($"The range can be at most {MaxRangeDays} days.");

        RuleFor(x => x.BuildingId).GreaterThan(0).When(x => x.BuildingId.HasValue);

        RuleFor(x => x.StatusCode)
            .Must(code => KnownCodes.Contains(code))
            .When(x => !string.IsNullOrWhiteSpace(x.StatusCode))
            .WithMessage("Unknown work order status.");
    }
}
