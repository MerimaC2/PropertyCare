using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using PropertyCare.API.RateLimiting;

namespace PropertyCare.Tests.Modules;

public class AuthRateLimitingTests
{
    private static readonly RateLimitRule FiveAMinute = new() { PermitLimit = 5, WindowSeconds = 60 };

    [Fact]
    public void SameIp_IsRejectedAfterThePermitLimit()
    {
        using var limiter = CreateLimiter(FiveAMinute);
        var client = Request("10.0.0.1");

        for (var i = 1; i <= 5; i++)
        {
            using var lease = limiter.AttemptAcquire(client);
            Assert.True(lease.IsAcquired, $"attempt {i} should pass");
        }

        using var rejected = limiter.AttemptAcquire(client);
        Assert.False(rejected.IsAcquired);
        Assert.True(rejected.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter));
        Assert.InRange(retryAfter.TotalSeconds, 1, 60);
    }

    [Fact]
    public void OtherIp_HasItsOwnCounter()
    {
        using var limiter = CreateLimiter(FiveAMinute);
        for (var i = 0; i < 5; i++)
        {
            limiter.AttemptAcquire(Request("10.0.0.1")).Dispose();
        }

        Assert.False(limiter.AttemptAcquire(Request("10.0.0.1")).IsAcquired);
        Assert.True(limiter.AttemptAcquire(Request("10.0.0.2")).IsAcquired);
    }

    [Fact]
    public void Options_AreReadFromConfiguration_WithDefaultsWhenMissing()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:Login:PermitLimit"] = "3",
                ["RateLimiting:Login:WindowSeconds"] = "30"
            })
            .Build();

        var options = config.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>()!;

        Assert.Equal(3, options.Login.PermitLimit);
        Assert.Equal(30, options.Login.WindowSeconds);
        Assert.Equal(20, options.Refresh.PermitLimit); // not configured -> default
        Assert.Equal(5, options.ChangePassword.PermitLimit);
    }

    private static PartitionedRateLimiter<HttpContext> CreateLimiter(RateLimitRule rule) =>
        PartitionedRateLimiter.Create<HttpContext, string>(ctx => AuthRateLimiting.PartitionByIp(ctx, rule));

    private static HttpContext Request(string ip)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        return context;
    }
}
