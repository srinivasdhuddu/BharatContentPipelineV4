using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SharedLibrary.Security;

/// <summary>
/// P1.5 — DI registration entry point for <see cref="IKeyProvider"/>.
/// Reason-trace Ns: <c>cinema.prelaunch.keys</c>.
///
/// <list type="bullet">
///   <item>Development → <see cref="CharterTripleKeyProvider"/>
///   singleton (well-known fixture triple).</item>
///   <item>non-Development → <see cref="EnvKeyProvider"/> singleton
///   (reads <c>RECEIPT_KEYS:D/E/N</c> from configuration; throws on
///   missing).</item>
/// </list>
/// </summary>
public static class KeyProviderServiceCollectionExtensions
{
    public const string Ns = "cinema.prelaunch.keys";

    /// <summary>
    /// Registers a singleton <see cref="IKeyProvider"/> appropriate
    /// for the current environment. Safe to call multiple times — last
    /// registration wins (per standard DI semantics).
    /// </summary>
    public static IServiceCollection AddBharatReceiptKeys(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            services.AddSingleton<IKeyProvider, CharterTripleKeyProvider>();
        }
        else
        {
            services.AddSingleton<IKeyProvider>(sp =>
                new EnvKeyProvider(sp.GetRequiredService<IConfiguration>()));
        }
        return services;
    }
}
