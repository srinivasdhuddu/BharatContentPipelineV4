using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SharedLibrary.Health;

/// <summary>
/// Locked by RELI.9.  Every microservice exposes:
///   GET /healthz  → liveness  (always 200 if process alive)
///   GET /readyz   → readiness (DB + RabbitMQ + Redis ping where applicable)
///
/// API Gateway aggregates into <c>/health/all</c>.
/// </summary>
public static class HealthExtensions
{
    public const string ReadinessTag = "readiness";

    public static IHealthChecksBuilder AddBharatHealthChecks(this IServiceCollection services)
        => services.AddHealthChecks();

    /// <summary>Maps <c>/healthz</c> (liveness, no checks) and <c>/readyz</c> (readiness-tagged checks).</summary>
    public static IEndpointRouteBuilder MapBharatHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/healthz", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
        {
            Predicate = _ => false, // liveness only — never run any check
        });
        endpoints.MapHealthChecks("/readyz", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains(ReadinessTag),
        });
        return endpoints;
    }
}

/// <summary>
/// Lightweight readiness probe for RabbitMQ.  Pings the connection (or attempts to open it).
/// </summary>
public sealed class RabbitMqHealthCheck : IHealthCheck
{
    private readonly Messaging.IMessageBus _bus;
    public RabbitMqHealthCheck(Messaging.IMessageBus bus) => _bus = bus;

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var conn = ((Messaging.RabbitMqMessageBus)_bus).Connection;
            return Task.FromResult(conn.IsOpen
                ? HealthCheckResult.Healthy("RabbitMQ open")
                : HealthCheckResult.Unhealthy("RabbitMQ connection closed"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(ex.Message));
        }
    }
}
