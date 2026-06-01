using System;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace SharedLibrary.Telemetry;

/// <summary>
/// LEVEL3 Phase 16 — operational endpoints.
///
/// <c>/healthz</c> returns <c>{status:"ok", commit, builtAt, service}</c>.
/// <c>/metrics</c> returns the Prometheus-style snapshot of
/// <see cref="RequestEnvelopeLogger"/> counters plus a synthetic
/// <c>requests_total</c> tally derived from <c>Bump("requests_total")</c>.
/// </summary>
public static class HealthEndpoints
{
    /// <summary>Map both endpoints onto the supplied app. Idempotent
    /// per call site (caller is responsible for not double-mapping).</summary>
    public static IEndpointRouteBuilder MapHealthAndMetrics(
        this IEndpointRouteBuilder endpoints,
        string serviceName,
        string? commit = null,
        string? builtAt = null)
    {
        if (endpoints is null) throw new ArgumentNullException(nameof(endpoints));
        if (string.IsNullOrEmpty(serviceName)) throw new ArgumentException("serviceName required", nameof(serviceName));

        var resolvedCommit  = commit  ?? ResolveCommit();
        var resolvedBuiltAt = builtAt ?? ResolveBuiltAt();

        endpoints.MapGet("/healthz", () => Results.Json(new
        {
            status  = "ok",
            service = serviceName,
            commit  = resolvedCommit,
            builtAt = resolvedBuiltAt,
        }));

        endpoints.MapGet("/metrics", () =>
        {
            var body = RequestEnvelopeLogger.FormatPrometheus();
            return Results.Text(body, "text/plain; version=0.0.4");
        });

        return endpoints;
    }

    private static string ResolveCommit()
    {
        var asm = Assembly.GetEntryAssembly() ?? Assembly.GetCallingAssembly();
        var attrs = asm.GetCustomAttributes<AssemblyMetadataAttribute>();
        foreach (var a in attrs)
        {
            if (string.Equals(a.Key, "GitCommit", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(a.Value))
                return a.Value;
        }
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        return info?.InformationalVersion ?? "unknown";
    }

    private static string ResolveBuiltAt()
    {
        var asm = Assembly.GetEntryAssembly() ?? Assembly.GetCallingAssembly();
        try
        {
            var loc = asm.Location;
            if (!string.IsNullOrEmpty(loc) && System.IO.File.Exists(loc))
                return System.IO.File.GetLastWriteTimeUtc(loc).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
        }
        catch { /* best effort */ }
        return "unknown";
    }
}
