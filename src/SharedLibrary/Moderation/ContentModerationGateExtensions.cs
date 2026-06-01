// P1.8 — DI registration for the content moderation gate.
// Reason-trace Ns: cinema.prelaunch.moderation.

using Microsoft.Extensions.DependencyInjection;

namespace SharedLibrary.Moderation;

/// <summary>
/// P1.8 — DI extension. Registers <see cref="IContentModerationGate"/>
/// as a singleton (gate holds no per-request state).
///
/// Depends on <c>IKeyProvider</c> being already registered via
/// <c>AddBharatReceiptKeys</c> (P1.5). Call order matters in
/// composition roots.
/// </summary>
public static class ContentModerationGateExtensions
{
    public const string Ns = "cinema.prelaunch.moderation";

    public static IServiceCollection AddBharatContentModeration(this IServiceCollection services)
    {
        services.AddSingleton<IContentModerationGate, ContentModerationGate>();
        return services;
    }
}
