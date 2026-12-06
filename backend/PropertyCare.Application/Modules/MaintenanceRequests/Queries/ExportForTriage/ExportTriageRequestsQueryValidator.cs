using PropertyCare.Application.Common.Export;

namespace PropertyCare.Application.Modules.MaintenanceRequests.Queries.ExportForTriage;

public sealed class ExportTriageRequestsQueryValidator : AbstractValidator<ExportTriageRequestsQuery>
{
    public ExportTriageRequestsQueryValidator()
    {
        RuleFor(x => x.Format).NotEmpty().WithMessage("Export format is required.");

        // A separate rule: When() covers every check before it in the same chain, NotEmpty included.
        RuleFor(x => x.Format)
            .Must(format => ExportFormats.All.Contains(format?.ToLowerInvariant()))
            .When(x => !string.IsNullOrEmpty(x.Format))
            .WithMessage("Export format must be csv or xlsx.");

        RuleFor(x => x.DateTo)
            .GreaterThanOrEqualTo(x => x.DateFrom!.Value)
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue)
            .WithMessage("The end date cannot be before the start date.");
    }
}
