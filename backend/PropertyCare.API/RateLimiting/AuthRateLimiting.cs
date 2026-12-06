using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PropertyCare.API.Models;

namespace PropertyCare.API.RateLimiting;

/// <summary>Limits for one auth endpoint: how many requests one client IP may send per window.</summary>
public sealed class RateLimitRule
{
    public int PermitLimit { get; init; }
    public int WindowSeconds { get; init; }
}

/// <summary>Bound from the "RateLimiting" section of appsettings.</summary>
public sealed class AuthRateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Strict: every attempt is a password guess.</summary>
    public RateLimitRule Login { get; init; } = new() { PermitLimit = 5, WindowSeconds = 60 };

    /// <summary>Looser: the SPA refreshes on its own when the access token expires.</summary>
    public RateLimitRule Refresh { get; init; } = new() { PermitLimit = 20, WindowSeconds = 60 };

    /// <summary>Strict like login: it checks the current password, so a stolen session could guess it.</summary>
    public RateLimitRule ChangePassword { get; init; } = new() { PermitLimit = 5, WindowSeconds = 60 };
}

/// <summary>
/// Rate limiting for the auth endpoints that check a secret (login, refresh, change password), to slow
/// down password guessing and token brute forcing. Each client IP gets its own fixed window; a request
/// over the limit gets 429 with a Retry-After header and the usual <see cref="ErrorDto"/> body.
/// </summary>
public static class AuthRateLimiting
{
    public const string LoginPolicy = "auth-login";
    public const string RefreshPolicy = "auth-refresh";
    public const string ChangePasswordPolicy = "auth-change-password";

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var options = config.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>()
            ?? new AuthRateLimitOptions();

        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(LoginPolicy, context => PartitionByIp(context, options.Login));
            limiter.AddPolicy(RefreshPolicy, context => PartitionByIp(context, options.Refresh));
            // Own policy (own counter), so changing the password and signing in again right after
            // do not use up each other's attempts.
            limiter.AddPolicy(ChangePasswordPolicy, context => PartitionByIp(context, options.ChangePassword));
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = WriteRejectionAsync;
        });

        return services;
    }

    /// <summary>
    /// One fixed-window counter per client IP. No queue: a request over the limit is rejected
    /// at once instead of waiting. Public so the tests can check the partitioning directly.
    /// </summary>
    public static RateLimitPartition<string> PartitionByIp(HttpContext context, RateLimitRule rule)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = rule.PermitLimit,
            Window = TimeSpan.FromSeconds(rule.WindowSeconds),
            QueueLimit = 0
        });
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken ct)
    {
        var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? (int)Math.Ceiling(retryAfter.TotalSeconds)
            : (int?)null;

        var response = context.HttpContext.Response;
        if (seconds is not null)
        {
            response.Headers.RetryAfter = seconds.Value.ToString();
        }

        // The SPA runs on another origin and cannot read Retry-After without an exposed header,
        // so the wait is also put in the message the login screen shows. A fixed window reports
        // its full length here, so the real wait can be shorter: hence "up to".
        var message = seconds is not null
            ? $"Too many attempts. Please wait up to {seconds} seconds and try again."
            : "Too many attempts. Please try again later.";

        await response.WriteAsJsonAsync(new ErrorDto { Code = "rate.limited", Message = message }, ct);
    }
}
