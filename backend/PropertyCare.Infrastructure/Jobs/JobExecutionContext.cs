namespace PropertyCare.Infrastructure.Jobs;

/// <summary>
/// The tenant a background job works for, per DI scope. A job has no JWT, so without this the
/// tenant filters would match nothing; the current user falls back to it when there is no request.
/// </summary>
public sealed class JobExecutionContext
{
    public int? TenantId { get; set; }
}
