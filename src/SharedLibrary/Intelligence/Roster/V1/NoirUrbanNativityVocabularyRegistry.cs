// Bharat Cinema OS · N22 Wave N22.4 — second tenant of the
// universal nativity vocabulary registry seam.
//
// Proves N=2 on the U.7-tier nativity-vocab seam (the 6th
// universal-substrate seam in the cumulative Phase-U stack). Ships
// ONE non-Hindu, non-Indian-rooted nativity slug
// ("neutral_urban_english") with a noir vocabulary lexicon that
// has zero overlap with the Indian-pilot bootstrap lexicons.
//
// Wires alongside the noir-urban-niche / noir-urban-style /
// noir-urban-axis-cell / T9-detective-rain-alley seed and composer
// tenants delivered in N20/N21.
//
// Ns: cinema.roster.nativity-vocabulary.noir-urban

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed class NoirUrbanNativityVocabularyRegistry : INativityVocabularyRegistry
{
    public const string NeutralUrbanEnglishSlug = "neutral_urban_english";

    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> _lex =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [NeutralUrbanEnglishSlug] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "alley", "rain", "neon", "detective", "informant", "notebook",
                "envelope", "asphalt", "saxophone", "trenchcoat", "fedora",
                "downtown", "precinct", "siren", "fire-escape", "streetlamp",
                "midnight", "shadow", "silhouette", "city"
            },
        };

    public int Count => _lex.Count;

    public IReadOnlyCollection<string> AllNativitySlugs => (IReadOnlyCollection<string>)_lex.Keys;

    public bool TryGetLexicon(string nativitySlug, out IReadOnlySet<string>? vocabulary)
    {
        if (_lex.TryGetValue(nativitySlug, out var vocab))
        {
            vocabulary = vocab;
            return true;
        }
        vocabulary = null;
        return false;
    }
}
