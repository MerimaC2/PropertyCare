using PropertyCare.Application.Modules.Lookups;

namespace PropertyCare.Application.Modules.AuditLog.Queries.GetLookups;

/// <summary>Dropdown data for the audit log filters: the users of the tenant.</summary>
public sealed class GetAuditLogLookupsQuery : IRequest<GetAuditLogLookupsQueryDto>
{
}

public sealed class GetAuditLogLookupsQueryDto
{
    /// <summary>Every user of the tenant, inactive ones too: their past changes stay in the log.</summary>
    public List<LookupItemDto> Users { get; init; } = [];
}
