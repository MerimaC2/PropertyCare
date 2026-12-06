using System.Security.Claims;
using PropertyCare.Application.Abstractions;
using PropertyCare.Infrastructure.Auth;
using PropertyCare.Infrastructure.Jobs;

namespace PropertyCare.API.Services;

/// <summary>
/// Reads the current user from the JWT claims of the active HTTP request. A background job has no
/// request: it has no user, and its tenant comes from <see cref="JobExecutionContext"/>.
/// </summary>
public sealed class AppCurrentUser : IAppCurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly JobExecutionContext _job;

    public AppCurrentUser(IHttpContextAccessor httpContextAccessor, JobExecutionContext job)
    {
        _httpContextAccessor = httpContextAccessor;
        _job = job;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public int? UserId =>
        int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public int? TenantId => _job.TenantId
        ?? (int.TryParse(Principal?.FindFirstValue(JwtTokenService.TenantIdClaim), out var id) ? id : null);

    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email);

    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);
}
