namespace PropertyCare.Application.Modules.Facilities.Units.Queries.List;

public sealed class ListUnitsQueryValidator : AbstractValidator<ListUnitsQuery>
{
    public ListUnitsQueryValidator()
    {
        RuleFor(x => x.MinAssetCount)
            .GreaterThanOrEqualTo(0)
            .When(x => x.MinAssetCount.HasValue)
            .WithMessage("Minimum asset count cannot be negative.");

        RuleFor(x => x.MaxAssetCount)
            .GreaterThanOrEqualTo(0)
            .When(x => x.MaxAssetCount.HasValue)
            .WithMessage("Maximum asset count cannot be negative.");

        RuleFor(x => x.MaxAssetCount)
            .GreaterThanOrEqualTo(x => x.MinAssetCount!.Value)
            .When(x => x.MinAssetCount.HasValue && x.MaxAssetCount.HasValue)
            .WithMessage("Maximum asset count cannot be lower than the minimum.");
    }
}
