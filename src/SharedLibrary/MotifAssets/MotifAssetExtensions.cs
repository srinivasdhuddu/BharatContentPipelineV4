// P1.10 — DI extension for the real motif audio library. Strict-prod
// (manifest path required), lenient-dev (stub binding).
// Reason-trace Ns: cinema.prelaunch.motif-library.

using System;
using System.IO;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SharedLibrary.MotifAssets;

public static class MotifAssetExtensions
{
    public const string Ns        = "cinema.prelaunch.motif-library";
    public const string ConfigKey = "BHARAT_MOTIF_LIBRARY__MANIFEST_PATH";

    /// <summary>
    /// Register an <see cref="IMotifAssetResolver"/> binding. Dev →
    /// stub. Non-Dev → filesystem-backed resolver that reads
    /// <see cref="ConfigKey"/>; missing key throws.
    /// </summary>
    public static IServiceCollection AddBharatMotifLibrary(
        this IServiceCollection services,
        IConfiguration config,
        IHostEnvironment env)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(env);

        if (env.IsDevelopment())
        {
            services.AddSingleton<IMotifAssetResolver, StubMotifAssetResolver>();
            return services;
        }

        var path = config[ConfigKey];
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException($"{Ns}|prod|{ConfigKey}-required");
        if (!File.Exists(path))
            throw new InvalidOperationException($"{Ns}|prod|manifest-missing|{path}");

        var manifest = FileSystemMotifAssetResolver.LoadManifest(path);
        services.AddSingleton<IMotifAssetResolver>(new FileSystemMotifAssetResolver(manifest));
        return services;
    }
}
