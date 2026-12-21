using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;

namespace ClaimGuard.Api.Security;

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Requests allowed per caller per window, across the whole API.</summary>
    public int PermitLimit { get; set; } = 100;

    /// <summary>Sign-in attempts allowed per IP address per window. Much lower, to slow password guessing.</summary>
    public int AuthPermitLimit { get; set; } = 10;

    /// <summary>Window length in seconds.</summary>
    public int WindowSeconds { get; set; } = 60;
}

public static class RateLimitingSetup
{
    public const string AuthPolicy = "auth";

    /// <summary>
    /// Rate limiting against unrestricted resource consumption and brute force (OWASP API4, API2):
    /// a global per-caller limit, plus a stricter per-IP limit on the sign-in endpoint.
    /// </summary>
    public static IServiceCollection AddClaimGuardRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var options = config.GetSection(RateLimitOptions.SectionName).Get<RateLimitOptions>() ?? new RateLimitOptions();
        var window = TimeSpan.FromSeconds(options.WindowSeconds);

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Signed-in callers are keyed by user ID (from the validated token), so one user can't
            // dodge the limit by switching IPs. Anonymous callers are keyed by IP address.
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(CallerKey(context), _ => Window(options.PermitLimit, window)));

            limiter.AddPolicy(AuthPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter($"ip:{context.Connection.RemoteIpAddress}",
                    _ => Window(options.AuthPermitLimit, window)));

            limiter.OnRejected = (ctx, _) =>
            {
                ctx.HttpContext.Response.Headers.RetryAfter = options.WindowSeconds.ToString(CultureInfo.InvariantCulture);
                return ValueTask.CompletedTask;
            };
        });

        return services;
    }

    private static string CallerKey(HttpContext context) =>
        context.User.FindFirstValue(ClaimNames.Subject) is { } userId
            ? $"user:{userId}"
            : $"ip:{context.Connection.RemoteIpAddress}";

    private static FixedWindowRateLimiterOptions Window(int permits, TimeSpan window) => new()
    {
        PermitLimit = permits,
        Window = window,
        QueueLimit = 0
    };
}
