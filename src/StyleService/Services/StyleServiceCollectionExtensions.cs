// Bharat Cinema OS \u00b7 N18 Phase U Wave U.5 \u2014 Style seam DI extension.
//
// One-call registration of the StyleService seam contract:
//   \u2022 IStyleProfileRegistry  \u2192 BharatBootstrapStyleProfileRegistry (signed default)
//   \u2022 IStyleResolver         \u2192 StyleResolver                       (rule-based)
//   \u2022 IStyleMatcher          \u2192 HeuristicStyleMatcher               (heuristic v1)
//   \u2022 ILoraStyleRegistry     \u2192 LoraStyleRegistry                   (file-backed manifest)
//
// Bootstrap defaults are the universal Cinema-OS substrate baseline.
// Tenants override any seam by registering an alternate implementation
// AFTER this call \u2014 last-registration-wins per DI semantics.
//
// Ns: cinema.style.di

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Style;

namespace StyleService.Services;

public static class StyleServiceCollectionExtensions
{
    public static IServiceCollection AddBharatStyleSeams(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IStyleProfileRegistry, BharatBootstrapStyleProfileRegistry>();
        services.AddSingleton<IStyleResolver, StyleResolver>();
        services.AddSingleton<IStyleMatcher, HeuristicStyleMatcher>();

        services.Configure<LoraStyleOptions>(configuration.GetSection("LoraStyle"));
        services.AddSingleton<ILoraStyleRegistry, LoraStyleRegistry>();

        return services;
    }
}
