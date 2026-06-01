using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace SharedLibrary.Diagnostics;

/// <summary>
/// OBS.1 — Single entry-point that wires OpenTelemetry traces + metrics + logs
/// for every Bharat microservice.  Call once from <c>Program.cs</c>:
/// <code>
/// builder.Services.AddBharatTelemetry(
///     builder.Configuration, builder.Environment, "OrchestratorService");
/// </code>
/// Reads OTLP endpoint from <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> (default
/// <c>http://otel-collector:4317</c>).
/// <para>
/// P1.7 — strict-prod / lenient-dev contract (Ns
/// <c>cinema.prelaunch.telemetry</c>):
/// outside <see cref="Environments.Development"/> the env-var is REQUIRED;
/// missing/blank values throw <see cref="InvalidOperationException"/> with
/// reason <c>cinema.prelaunch.telemetry|prod|OTEL_EXPORTER_OTLP_ENDPOINT-required</c>.
/// In Development the OTLP exporter silently no-ops, so tests don't need the
/// observability stack.  Prometheus <c>/metrics</c> scrape is always wired.
/// </para>
/// </summary>
public static class TelemetryExtensions
{
    /// <summary>Reason-trace namespace for the P1.7 hardening surface.</summary>
    public const string Ns = "cinema.prelaunch.telemetry";

    /// <summary>IConfiguration key for the OTLP collector endpoint.</summary>
    public const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <param name="serviceName">Logical service name e.g. <c>"OrchestratorService"</c>.
    /// Becomes the <c>service.name</c> resource attribute in every span/metric/log.</param>
    public static IServiceCollection AddBharatTelemetry(
        this IServiceCollection services,
        IConfiguration config,
        IHostEnvironment env,
        string serviceName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(env);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var otlpEndpoint = config[OtlpEndpointKey];
        var otlpEnabled  = !string.IsNullOrWhiteSpace(otlpEndpoint);

        if (!env.IsDevelopment() && !otlpEnabled)
        {
            throw new InvalidOperationException(
                $"{Ns}|prod|{OtlpEndpointKey}-required");
        }

        var resourceBuilder = ResourceBuilder.CreateDefault()
            .AddService(serviceName: serviceName, serviceVersion: "1.0.0")
            .AddAttributes(new Dictionary<string, object>
            {
                ["service.namespace"] = BharatTelemetry.ServiceNamespace,
                ["deployment.environment"] = env.EnvironmentName,
            });

        services.AddOpenTelemetry()
            .ConfigureResource(rb => rb
                .AddService(serviceName: serviceName, serviceVersion: "1.0.0")
                .AddAttributes(new Dictionary<string, object>
                {
                    ["service.namespace"] = BharatTelemetry.ServiceNamespace,
                    ["deployment.environment"] = env.EnvironmentName,
                }))
            // ── Tracing ──────────────────────────────────────────────────────
            .WithTracing(t =>
            {
                t.AddSource(BharatTelemetry.AllActivitySources);
                t.AddAspNetCoreInstrumentation(o =>
                {
                    o.RecordException = true;
                    o.Filter = ctx =>
                        !ctx.Request.Path.StartsWithSegments("/health") &&
                        !ctx.Request.Path.StartsWithSegments("/metrics");
                });
                t.AddHttpClientInstrumentation(o => o.RecordException = true);
                t.AddSqlClientInstrumentation(o =>
                {
                    o.SetDbStatementForText = true;
                    o.RecordException = true;
                });
                if (otlpEnabled)
                {
                    t.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint!));
                }
            })
            // ── Metrics ──────────────────────────────────────────────────────
            .WithMetrics(m =>
            {
                m.AddMeter(BharatTelemetry.AllMetersExtended);
                m.AddAspNetCoreInstrumentation();
                m.AddHttpClientInstrumentation();
                m.AddRuntimeInstrumentation();
                m.AddProcessInstrumentation();
                // P1.7 — Prometheus direct-scrape endpoint (always on, mapped
                // separately via MapBharatMetrics()).
                m.AddPrometheusExporter();
                if (otlpEnabled)
                {
                    m.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint!));
                }
            });

        // ── Structured logging via Serilog → OTLP ────────────────────────────
        services.AddLogging(lb =>
        {
            lb.AddOpenTelemetry(o =>
            {
                o.SetResourceBuilder(resourceBuilder);
                o.IncludeFormattedMessage = true;
                o.IncludeScopes = true;
                o.ParseStateValues = true;
                if (otlpEnabled)
                {
                    o.AddOtlpExporter(e => e.Endpoint = new Uri(otlpEndpoint!));
                }
            });
        });

        return services;
    }

    /// <summary>
    /// P1.7 — kept for backwards compatibility with the original signature;
    /// internally delegates to the env-aware overload. Treats the caller as
    /// Production for the purposes of the strict OTLP requirement.
    /// </summary>
    [Obsolete("P1.7: pass IHostEnvironment via the 4-arg overload so the " +
              "strict-prod / lenient-dev contract is honored.", error: false)]
    public static IServiceCollection AddBharatTelemetry(
        this IServiceCollection services,
        IConfiguration config,
        string serviceName)
        => AddBharatTelemetry(services, config, new FixedHostEnvironment("Production"), serviceName);

    private sealed class FixedHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Bharat";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}

