// P1.7 — Prometheus /metrics endpoint wiring helper.
// Reason-trace Ns: cinema.prelaunch.telemetry.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using OpenTelemetry.Metrics;

namespace SharedLibrary.Diagnostics;

/// <summary>
/// OBS.2 — Maps the OpenTelemetry Prometheus scraping endpoint at
/// <c>/metrics</c> with anonymous access so the in-cluster Prometheus
/// can scrape it without an auth token. The route returns the standard
/// Prometheus text-exposition payload.
/// </summary>
public static class MetricsEndpointExtensions
{
    /// <summary>Fixed scrape path; mirrors infra/observability/prometheus.yml.</summary>
    public const string MetricsPath = "/metrics";

    /// <summary>
    /// Map <c>/metrics</c> and tag it <see cref="EndpointMetadataExtensions.AllowAnonymous{T}(T)"/>
    /// so it survives the P1.6 default-secure <c>FallbackPolicy</c>. Idempotent.
    /// </summary>
    public static IEndpointConventionBuilder MapBharatMetrics(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.MapPrometheusScrapingEndpoint(MetricsPath)
                  .AllowAnonymous();
    }
}
