// Bharat Cinema OS · N20 Wave N20.2 — NoirUrban niche tenant.
//
// Second `INicheRegistry` tenant exercising the additive
// string-keyed surface added to the U.4 seam in N20.2. Declares ONE
// niche (`"noir-urban"`) with neutral non-Hindu / non-Indian
// descriptors so the universal Cinema OS can ship a noir-detective
// niche without touching the closed `Niche` enum (which carries
// the 8 bootstrap Indian niches as bootstrap defaults).
//
// Bridging contract: this registry returns EMPTY for every
// enum-keyed query (`AllNiches`, `TryGet(Niche)`, `Contains(Niche)`)
// — the noir-urban niche lives EXCLUSIVELY on the string-keyed
// surface. Composition roots wanting both the bootstrap enum-keyed
// niches AND noir-urban compose two registries (last-registration-
// wins per scope, per the U.4 RosterServiceCollectionExtensions
// comment).
//
// Ns: cinema.roster.niche.noir-urban

using System;
using System.Collections.Generic;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed class NoirUrbanNicheRegistry : INicheRegistry
{
    /// <summary>Opaque string key for the noir-urban niche family.</summary>
    public const string NoirUrbanKey = "noir-urban";

    private readonly UniversalNicheDefaults _noirUrban = new(
        NicheKey: NoirUrbanKey,
        DisplayName: "Noir Urban",
        DefaultStoryAxisTag: "T9-detective-rain-alley",
        DefaultNativityAxisTag: "N9-neutral-urban-english",
        DefaultFormatAxisTag: "F1-full-3d-runtime-cinema",
        ExpertPromptContext:
            "A noir-urban niche: rain-slick night streets, neon shop signage, " +
            "long shadows, hand-held camera, ambient saxophone, " +
            "morally-grey adult dialogue. No mythological iconography. " +
            "No religious iconography. No national-cultural iconography.",
        Hashtags: new[] { "#noir", "#urban", "#detective", "#rain-alley" });

    // --- enum-keyed surface: empty (this tenant has no enum niches) -
    public IReadOnlyList<Niche> AllNiches => Array.Empty<Niche>();
    public NicheDefaults? TryGet(Niche niche) => null;
    public bool Contains(Niche niche) => false;

    // --- string-keyed surface: the noir-urban niche only ------------
    public IReadOnlyList<string> AllNicheKeys => new[] { NoirUrbanKey };

    public UniversalNicheDefaults? TryGetByKey(string nicheKey)
        => string.Equals(nicheKey, NoirUrbanKey, StringComparison.Ordinal)
            ? _noirUrban
            : null;

    public bool ContainsKey(string nicheKey)
        => string.Equals(nicheKey, NoirUrbanKey, StringComparison.Ordinal);
}
