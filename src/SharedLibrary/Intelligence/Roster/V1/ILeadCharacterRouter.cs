// Bharat Cinema OS · P-CLEAN S5 — Universal Lead-Character Router seam.
//
// Replaces hard-coded character-name branching in product code. Lead
// routing is now opaque: the router takes a `CharacterId` (from
// `ICharacterRoster`) and returns a generic `LeadRouteDecision`.
// Character-specific personalities live in the data file consumed by
// the roster, NOT in C# branches.
//
// Default DI binding: `NullLeadCharacterRouter` (always returns default route).
//
// Ns: cinema.routing.lead

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed record LeadRouteDecision(
    string RouteId,
    bool IsDefaultRoute,
    string ReasonNs,
    System.Collections.Generic.IReadOnlyDictionary<string, string> OpaqueDirectives);

public interface ILeadCharacterRouter
{
    LeadRouteDecision Route(string? leadCharacterId);
}

public sealed class NullLeadCharacterRouter : ILeadCharacterRouter
{
    private const string Ns = "cinema.routing.lead";

    private static readonly LeadRouteDecision Default = new(
        RouteId: "default",
        IsDefaultRoute: true,
        ReasonNs: $"{Ns}|null-router|no-character-routes-registered",
        OpaqueDirectives: new System.Collections.Generic.Dictionary<string, string>());

    public LeadRouteDecision Route(string? leadCharacterId) => Default;
}
