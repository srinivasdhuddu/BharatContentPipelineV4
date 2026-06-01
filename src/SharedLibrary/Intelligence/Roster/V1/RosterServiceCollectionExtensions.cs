// Bharat Cinema OS · P-CLEAN S5 — Roster seam DI extension.
//
// One-call registration of the 5 protocol seam interfaces with their
// `Null*` defaults. Every microservice that needs roster/registry/engine/
// budget/router access calls `services.AddBharatRosterSeams()` and receives
// honest no-data implementations.
//
// As S6..S10 land, individual services may swap a Null* default for a
// data-driven implementation (file/db backed) by registering AFTER this
// call — last registration wins for the default scope.
//
// Ns: cinema.roster.di

using Microsoft.Extensions.DependencyInjection;

namespace SharedLibrary.Intelligence.Roster.V1;

public static class RosterServiceCollectionExtensions
{
    public static IServiceCollection AddBharatRosterSeams(this IServiceCollection services)
    {
        services.AddSingleton<ICharacterRoster, NullCharacterRoster>();
        services.AddSingleton<IStoryRegistry, NullStoryRegistry>();
        services.AddSingleton<IShotGraphEngine, NullShotGraphEngine>();
        services.AddSingleton<IFormatBudget, NullFormatBudget>();
        services.AddSingleton<ILeadCharacterRouter, NullLeadCharacterRouter>();
        // N18 Phase U Wave U.4: signed per-niche defaults registry
        // (real Bharat-bootstrap impl, not Null). Tenants may
        // register their own INicheRegistry AFTER this call.
        services.AddSingleton<INicheRegistry, BharatBootstrapNicheRegistry>();
        return services;
    }
}
