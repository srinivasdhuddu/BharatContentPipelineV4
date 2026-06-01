using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Security;

namespace ApiGateway;

/// <summary>
/// SEC.8 — Built-in .NET 10 rate limiter.  Two policies:
///   • <c>global</c> — fixed-window token bucket on remote IP, RPS from
///     <c>BHARAT_RATELIMIT__GLOBAL_RPS</c> (default 100 RPS).
///   • <c>jobcreate</c> — sliding-window per <c>X-Bharat-User</c>, capped at
///     <c>BHARAT_RATELIMIT__JOBCREATE_PER_USER_PER_HOUR</c> (default 30/h).
///
/// Apply <c>jobcreate</c> via <c>app.UseRateLimiter()</c> and tagging the
/// matching Ocelot route in <c>ocelot.json</c> with the upstream policy name.
/// </summary>
public static class BharatRateLimiting
{
    public const string GlobalPolicy    = "global";
    public const string JobCreatePolicy = "jobcreate";

    /// <summary>
    /// P1.6 — Per-tenant sliding-window policy partitioned by the
    /// <c>X-Bharat-Tenant</c> header. Default 300 req/min/tenant via
    /// <c>BHARAT_RATELIMIT__TENANT_PER_MINUTE</c>. Falls back to the
    /// remote IP address when the tenant header is absent (e.g. anon
    /// /health probes) so the limiter cannot be bypassed by simply
    /// dropping the header.
    /// </summary>
    public const string TenantPolicy = "tenant";

    public static IServiceCollection AddBharatRateLimiting(
        this IServiceCollection services, IConfiguration config)
    {
        var globalRps = int.TryParse(config["BHARAT_RATELIMIT__GLOBAL_RPS"], out var g) ? g : 100;
        var jobPerHour = int.TryParse(config["BHARAT_RATELIMIT__JOBCREATE_PER_USER_PER_HOUR"], out var j) ? j : 30;
        var tenantPerMinute = int.TryParse(config["BHARAT_RATELIMIT__TENANT_PER_MINUTE"], out var t) ? t : 300;

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (ctx, ct) =>
            {
                ctx.HttpContext.Response.Headers["Retry-After"] = "60";
                await ctx.HttpContext.Response.WriteAsync("rate limit exceeded", ct);
            };

            // Global per-IP token bucket.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetTokenBucketLimiter(
                    partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new TokenBucketRateLimiterOptions
                    {
                        TokenLimit          = globalRps * 2,
                        TokensPerPeriod     = globalRps,
                        ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit          = 0,
                        AutoReplenishment   = true,
                    }));

            // Per-user sliding window for job-create.
            options.AddPolicy(JobCreatePolicy, ctx =>
            {
                var user = ctx.Request.Headers[BharatAuthHeaders.User].ToString();
                if (string.IsNullOrWhiteSpace(user)) user = ctx.Connection.RemoteIpAddress?.ToString() ?? "anon";
                return RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: user,
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit       = jobPerHour,
                        Window            = TimeSpan.FromHours(1),
                        SegmentsPerWindow = 6,
                        QueueLimit        = 0,
                    });
            });

            // P1.6 — Per-tenant sliding window. Partitioned on the
            // X-Bharat-Tenant header (which is gateway-stamped from the
            // JWT `tid` claim) with a remote-IP fallback for anon traffic.
            options.AddPolicy(TenantPolicy, ctx =>
            {
                var tenant = ctx.Request.Headers[BharatAuthHeaders.Tenant].ToString();
                if (string.IsNullOrWhiteSpace(tenant))
                    tenant = ctx.Connection.RemoteIpAddress?.ToString() ?? "anon";
                return RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: tenant,
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit       = tenantPerMinute,
                        Window            = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 6,
                        QueueLimit        = 0,
                    });
            });
        });

        return services;
    }
}
