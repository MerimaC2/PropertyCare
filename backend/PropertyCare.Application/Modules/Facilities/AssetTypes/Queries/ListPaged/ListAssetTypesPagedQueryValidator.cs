namespace PropertyCare.Application.Modules.Facilities.AssetTypes.Queries.ListPaged;

public sealed class ListAssetTypesPagedQueryValidator : AbstractValidator<ListAssetTypesPagedQuery>
{
    public ListAssetTypesPagedQueryValidator()
    {
        RuleFor(x => x.MinSlaHours)
            .GreaterThanOrEqualTo(0)
            .When(x => x.MinSlaHours.HasValue)
            .WithMessage("Minimum SLA cannot be negative.");

        RuleFor(x => x.MaxSlaHours)
            .GreaterThanOrEqualTo(0)
            .When(x => x.MaxSlaHours.HasValue)
            .WithMessage("Maximum SLA cannot be negative.");

        RuleFor(x => x.MaxSlaHours)
            .GreaterThanOrEqualTo(x => x.MinSlaHours!.Value)
            .When(x => x.MinSlaHours.HasValue && x.MaxSlaHours.HasValue)
            .WithMessage("Maximum SLA cannot be lower than the minimum.");
    }
}
