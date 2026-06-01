using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SharedLibrary.Secrets;

/// <summary>
/// SEC.1 — single entry-point for secret resolution across all Bharat services.
/// Resolution order (first match wins):
///   1. Azure Key Vault, when <c>AZURE_KEY_VAULT__URI</c> is set
///      (requires `Azure.Identity` + `Azure.Extensions.AspNetCore.Configuration.Secrets`
///      packages; wired in DEPLOY when those land).  This stub registers a
///      <see cref="ISecretSource"/> placeholder so callers compile today and
///      transparently upgrade later.
///   2. <c>appsettings.{env}.json</c> + user-secrets (Development).
///   3. Environment variables (Production fallback / docker-compose).
///
/// Usage:
/// <code>
/// builder.Configuration.AddBharatSecrets(builder.Environment);
/// </code>
/// </summary>
public static class SecretsExtensions
{
    public const string KeyVaultUriKey = "AZURE_KEY_VAULT__URI";

    public static IConfigurationBuilder AddBharatSecrets(
        this IConfigurationBuilder builder,
        IHostEnvironment env)
    {
        // Step 1 — env vars (always last, but added here so user-secrets can override).
        builder.AddEnvironmentVariables();

        // Step 2 — user-secrets in Development.
        if (env.IsDevelopment())
        {
            try { builder.AddUserSecrets(System.Reflection.Assembly.GetEntryAssembly()!, optional: true); }
            catch { /* no UserSecretsId attribute → skip silently */ }
        }

        // Step 3 — Azure Key Vault (when configured).  Activated by DEPLOY batch
        // once the Azure.Identity package lands; until then the URI being set
        // simply emits a startup warning via the host logger.
        var built = builder.Build();
        var kvUri = built[KeyVaultUriKey];
        if (!string.IsNullOrWhiteSpace(kvUri))
        {
            // Placeholder — DEPLOY will replace with:
            //   builder.AddAzureKeyVault(new Uri(kvUri), new DefaultAzureCredential());
            Console.WriteLine($"[SEC.1] AZURE_KEY_VAULT__URI={kvUri} detected. " +
                              "Key Vault provider activates in DEPLOY batch.");
        }
        return builder;
    }

    /// <summary>Registers a placeholder secret-source so DI consumers compile today.</summary>
    public static IServiceCollection AddBharatSecrets(this IServiceCollection services)
    {
        services.AddSingleton<ISecretSource, ConfigurationSecretSource>();
        return services;
    }
}

public interface ISecretSource
{
    string? Get(string key);
    Task<string?> GetAsync(string key, CancellationToken ct = default);
}

internal sealed class ConfigurationSecretSource : ISecretSource
{
    private readonly IConfiguration _config;
    public ConfigurationSecretSource(IConfiguration config) => _config = config;
    public string? Get(string key) => _config[key];
    public Task<string?> GetAsync(string key, CancellationToken ct = default) => Task.FromResult(_config[key]);
}
