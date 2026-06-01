// P1.8 — DI registration for IYouTubeVideoMonitor. Strict-prod /
// lenient-dev pattern mirroring P1.3 / P1.5 / P1.7.
// Reason-trace Ns: cinema.prelaunch.ytmonitor.

using System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SharedLibrary.YouTubeMonitoring;

public static class YouTubeMonitoringExtensions
{
    public const string Ns        = "cinema.prelaunch.ytmonitor";
    public const string ConfigKey = YouTubeDataApiV3VideoMonitor.ConfigKey;

    /// <summary>
    /// Register an <see cref="IYouTubeVideoMonitor"/> appropriate for
    /// the current environment.
    ///
    /// Development:
    ///   <see cref="StubYouTubeVideoMonitor"/> — deterministic, no network.
    /// Non-Development:
    ///   <see cref="YouTubeDataApiV3VideoMonitor"/> if YOUTUBE_DATA_API__KEY
    ///   is present in <see cref="IConfiguration"/>; otherwise throws
    ///   <see cref="InvalidOperationException"/> with reason
    ///   <c>cinema.prelaunch.ytmonitor|prod|YOUTUBE_DATA_API__KEY-required</c>.
    /// </summary>
    public static IServiceCollection AddBharatYouTubeMonitoring(
        this IServiceCollection services,
        IConfiguration          config,
        IHostEnvironment        env)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(env);

        if (env.IsDevelopment())
        {
            services.AddSingleton<IYouTubeVideoMonitor, StubYouTubeVideoMonitor>();
            return services;
        }

        var key = config[ConfigKey];
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException($"{Ns}|prod|{ConfigKey}-required");

        services.AddHttpClient<IYouTubeVideoMonitor>(c =>
            {
                c.Timeout = TimeSpan.FromSeconds(10);
            })
            .AddTypedClient<IYouTubeVideoMonitor>((http, sp) =>
                new YouTubeDataApiV3VideoMonitor(http, key!));
        return services;
    }
}
