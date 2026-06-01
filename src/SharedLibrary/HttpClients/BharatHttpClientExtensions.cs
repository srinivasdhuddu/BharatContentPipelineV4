using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Extensions.Http;

namespace SharedLibrary.HttpClients;

/// <summary>
/// CL.8 — Centralised typed/named-client registration for every internal
/// service-to-service HTTP call in the pipeline.
///
/// Every service that needs to call another service should be:
///   <code>builder.Services.AddBharatHttpClients(builder.Configuration, ServiceNames.AssetFactory, ServiceNames.CinematicRender);</code>
///
/// Each client gets:
///   • Base URL resolved from <c>Services:{ServiceName}</c> with a
///     <c>http://{lowercase-name}:8080</c> default that matches docker-compose DNS.
///   • Per-service timeout (long for asset/render pipelines, short for control APIs).
///   • Polly retry policy: exponential back-off on 5xx + 408 + transient HttpRequestException.
///
/// Per §2.6 Microservice Independence Rule, this extension only wires HTTP
/// clients (runtime-only coupling). It introduces no compile-time dependency
/// from one microservice on another — callers receive an <c>HttpClient</c>
/// from <c>IHttpClientFactory.CreateClient(ServiceNames.X)</c> and speak JSON.
/// </summary>
public static class BharatHttpClientExtensions
{
    /// <summary>
    /// Default per-service timeouts. Long enough for the heaviest known operation
    /// (e.g. CinematicRender FFmpeg pass, AssetFactory GPT-Image render, YouTube upload).
    /// Override per-service via <c>HttpClients:{ServiceName}:TimeoutSeconds</c>.
    /// </summary>
    private static readonly Dictionary<string, TimeSpan> DefaultTimeouts =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [ServiceNames.Script]            = TimeSpan.FromMinutes(3),
            [ServiceNames.Translation]       = TimeSpan.FromMinutes(10),
            [ServiceNames.Voice]             = TimeSpan.FromMinutes(5),
            [ServiceNames.Bgm]               = TimeSpan.FromMinutes(5),
            [ServiceNames.AssetFactory]      = TimeSpan.FromMinutes(30),  // GPT-Image 30-60 s/scene
            [ServiceNames.Timeline]          = TimeSpan.FromMinutes(5),
            [ServiceNames.CinematicRender]   = TimeSpan.FromMinutes(60),  // long FFmpeg passes
            [ServiceNames.SceneIntelligence] = TimeSpan.FromMinutes(5),
            [ServiceNames.Style]             = TimeSpan.FromMinutes(3),
            [ServiceNames.Content]           = TimeSpan.FromMinutes(5),
            [ServiceNames.YouTube]           = TimeSpan.FromHours(2),     // multi-GB uploads
            [ServiceNames.Lab]               = TimeSpan.FromMinutes(10),
            [ServiceNames.Orchestrator]      = TimeSpan.FromMinutes(5),
            [ServiceNames.AssetIntelligence] = TimeSpan.FromMinutes(15),
            [ServiceNames.VideoLab]          = TimeSpan.FromMinutes(60),
        };

    /// <summary>
    /// Register one or more named HTTP clients for the listed service names.
    /// </summary>
    public static IServiceCollection AddBharatHttpClients(
        this IServiceCollection services,
        IConfiguration configuration,
        params string[] serviceNames)
    {
        if (serviceNames is null || serviceNames.Length == 0)
            throw new ArgumentException(
                "Specify at least one service name from SharedLibrary.HttpClients.ServiceNames.",
                nameof(serviceNames));

        foreach (var name in serviceNames)
            services.AddBharatHttpClient(configuration, name);

        return services;
    }

    /// <summary>
    /// Register a single named HTTP client. Useful when only one downstream is needed.
    /// </summary>
    public static IServiceCollection AddBharatHttpClient(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName))
            throw new ArgumentException("Service name required.", nameof(serviceName));

        var defaultUrl = $"http://{serviceName.ToLowerInvariant()}:8080";
        var configuredUrl = configuration[$"Services:{serviceName}"] ?? defaultUrl;

        var timeoutSecondsRaw = configuration[$"HttpClients:{serviceName}:TimeoutSeconds"];
        TimeSpan timeout = int.TryParse(timeoutSecondsRaw, out var s) && s > 0
            ? TimeSpan.FromSeconds(s)
            : DefaultTimeouts.TryGetValue(serviceName, out var t) ? t : TimeSpan.FromMinutes(5);

        services.AddHttpClient(serviceName, c =>
        {
            c.BaseAddress = new Uri(configuredUrl);
            c.Timeout = timeout;
        })
        .AddPolicyHandler(BuildRetryPolicy(serviceName));

        return services;
    }

    /// <summary>
    /// Polly v8 retry policy: 3 attempts on transient failures
    /// (HttpRequestException, 5xx, 408) with exponential back-off (250 ms × 2^n
    /// + small jitter, max ≈ 4 s). Short on purpose: long stage operations
    /// already have orchestrator-level retry via Hangfire.
    /// </summary>
    private static IAsyncPolicy<HttpResponseMessage> BuildRetryPolicy(string serviceName)
    {
        var jitter = new Random();
        return HttpPolicyExtensions
            .HandleTransientHttpError() // 5xx + 408 + HttpRequestException
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: attempt =>
                    TimeSpan.FromMilliseconds(250 * Math.Pow(2, attempt - 1))
                    + TimeSpan.FromMilliseconds(jitter.Next(0, 100)));
    }
}
