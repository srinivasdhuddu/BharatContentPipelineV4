// Bharat Cinema OS · PilotFence substrate · PF-1.
//
// Generic rule for fencing a pilot/legacy namespace out of clean
// chassis assemblies. Pilot-AGNOSTIC: the rule itself carries no
// product name; First-Movie / SecondMovie / FilmN are just data rows
// in a signed PilotFenceManifest.
//
// Reason-trace Ns = "cinema.pf.rule".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

using System.Collections.Generic;

public sealed record PilotFenceRule(
    string                  Schema,
    string                  PilotId,
    string                  NamespacePrefix,
    IReadOnlyList<string>   TypeNamePrefixes,
    IReadOnlyList<string>   TypeNameExactMatches,
    IReadOnlyList<string>   TypeNamePrefixExclusions,
    int                     InventoryCount,
    IReadOnlyList<PilotFenceInventoryEntry> Inventory)
{
    public const string SchemaTag = "cinema.pf.rule.v1";
}
