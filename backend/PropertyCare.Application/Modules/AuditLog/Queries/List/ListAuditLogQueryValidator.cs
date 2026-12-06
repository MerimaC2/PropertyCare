using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.AuditLog.Queries.List;

public sealed class ListAuditLogQueryValidator : AbstractValidator<ListAuditLogQuery>
{
    public ListAuditLogQueryValidator()
    {
        RuleFor(x => x.EntityType)
            .Must(t => AuditLogEntity.EntityTypes.All.Contains(t))
            .When(x => !string.IsNullOrEmpty(x.EntityType))
            .WithMessage("Unknown record type.");

        RuleFor(x => x.Action)
            .Must(a => AuditLogEntity.Actions.All.Contains(a))
            .When(x => !string.IsNullOrEmpty(x.Action))
            .WithMessage("Unknown action.");

        RuleFor(x => x.UserId)
            .GreaterThan(0)
            .When(x => x.UserId.HasValue);

        RuleFor(x => x.RequestId)
            .GreaterThan(0)
            .When(x => x.RequestId.HasValue);

        RuleFor(x => x.DateTo)
            .GreaterThanOrEqualTo(x => x.DateFrom!.Value)
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue)
            .WithMessage("The end date cannot be before the start date.");
    }
}
