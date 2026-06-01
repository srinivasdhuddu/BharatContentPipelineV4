// Bharat Cinema OS · N23 Wave N23.2 — SciFiCorridor niche tenant.
//
// Third `INicheRegistry` tenant on the U.4 string-keyed surface,
// pushing the U.4 seam from N=2 to N=3. Declares ONE niche
// (`"scifi-corridor"`) with neutral non-Hindu / non-noir
// descriptors — proves the universal Cinema OS accepts niches
// from arbitrary story-domains without touching the closed enum
// or the bootstrap registry.
//
// Bridging contract: returns empty for every enum-keyed query;
// the sci-fi niche lives exclusively on the string-keyed surface.
//
// Ns: cinema.roster.niche.scifi-corridor

using System;
using System.Collections.Generic;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed class SciFiCorridorNicheRegistry : INicheRegistry
{
    /// <summary>Opaque string key for the sci-fi-corridor niche family.</summary>
    public const string SciFiCorridorKey = "scifi-corridor";

    private readonly UniversalNicheDefaults _scifi = new(
        NicheKey: SciFiCorridorKey,
        DisplayName: "Sci-Fi Corridor",
        DefaultStoryAxisTag: "T14-scifi-corridor-breach",
        DefaultNativityAxisTag: "N14-neutral-corridor-english",
        DefaultFormatAxisTag: "F1-full-3d-runtime-cinema",
        ExpertPromptContext:
            "A sci-fi corridor niche: industrial blast-door corridor, " +
            "cyan holographic console glow, amber emergency strobes, " +
            "ventilation steam, engineer and reconnaissance drone two-hander. " +
            "No mythological iconography. No religious iconography. " +
            "No national-cultural iconography. No noir-detective tropes.",
        Hashtags: new[] { "#scifi", "#corridor", "#breach", "#engineer-drone" });

    // --- enum-keyed surface: empty (this tenant has no enum niches) -
    public IReadOnlyList<Niche> AllNiches => Array.Empty<Niche>();
    public NicheDefaults? TryGet(Niche niche) => null;
    public bool Contains(Niche niche) => false;

    // --- string-keyed surface: the sci-fi-corridor niche only -------
    public IReadOnlyList<string> AllNicheKeys => new[] { SciFiCorridorKey };

    public UniversalNicheDefaults? TryGetByKey(string nicheKey)
        => string.Equals(nicheKey, SciFiCorridorKey, StringComparison.Ordinal)
            ? _scifi
            : null;

    public bool ContainsKey(string nicheKey)
        => string.Equals(nicheKey, SciFiCorridorKey, StringComparison.Ordinal);
}
