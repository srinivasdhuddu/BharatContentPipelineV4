using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Narrative.Multiverse;
using SharedLibrary.Narrative.Mutation;

namespace NarrativeService.Services.SelfCorrection;

/// <summary>
/// BNOS Commit 17 — single source of truth for ISelfCorrectionLoop wiring.
/// <para>
/// Called from <c>Program.cs</c> in production, and from
/// <c>ParetoLoopSoakTests</c> to verify the flag-on path resolves end-to-end
/// without spinning up Kestrel.
/// </para>
/// </summary>
public static class SelfCorrectionRegistration
{
    public const string MultiverseEnabledKey = "Multiverse:Enabled";

    /// <summary>
    /// BNOS Phase I §G5 promotion — default flipped from <c>false</c> to
    /// <c>true</c>. Multiverse-Lite has soaked through C17 + telemetry +
    /// lens + frontier replay and is now the production default. Operators
    /// can still opt out by setting <c>Multiverse:Enabled=false</c> in
    /// configuration.
    /// </summary>
    public const bool MultiverseEnabledDefault = true;

    /// <summary>
    /// Registers <see cref="ISelfCorrectionLoop"/> based on
    /// <c>Multiverse:Enabled</c>. Default (true) ⇒
    /// <see cref="ParetoBoundedSelfCorrectionLoop"/> with the locked
    /// default generator / scorer / weights; explicit <c>false</c> ⇒
    /// <see cref="DefaultSelfCorrectionLoop"/>.
    /// <para>
    /// Caller is responsible for prior <see cref="INarrativeMutationWriter"/>
    /// and <see cref="DefaultMutationStrategy"/> registrations.
    /// </para>
    /// </summary>
    public static IServiceCollection AddBharatSelfCorrection(
        this IServiceCollection services, IConfiguration configuration)
    {
        var multiverseEnabled = configuration.GetValue<bool>(MultiverseEnabledKey, MultiverseEnabledDefault);
        if (multiverseEnabled)
        {
            services.AddSingleton<IGraphVariantGenerator>(new DefaultGraphVariantGenerator());
            services.AddSingleton<IMultiObjectiveScorer>(DefaultMultiObjectiveScorer.Instance);
            services.AddSingleton<ISelfCorrectionLoop>(sp => new ParetoBoundedSelfCorrectionLoop(
                sp.GetRequiredService<IGraphVariantGenerator>(),
                sp.GetRequiredService<IMultiObjectiveScorer>(),
                sp.GetRequiredService<INarrativeMutationWriter>()));
        }
        else
        {
            services.AddSingleton<ISelfCorrectionLoop, DefaultSelfCorrectionLoop>();
        }
        return services;
    }
}
