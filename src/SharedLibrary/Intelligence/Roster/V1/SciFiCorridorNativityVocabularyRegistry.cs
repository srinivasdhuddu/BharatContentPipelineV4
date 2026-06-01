// Bharat Cinema OS · N23 Wave N23.4 — third tenant of the
// universal nativity vocabulary registry seam.
//
// Proves N=3 on the U.7-tier nativity-vocab seam (closes the
// six-universal-substrate-seam tenancy stack at N>=3 with a third
// non-Hindu, non-noir domain — sci-fi corridor breach). Ships ONE
// nativity slug ("neutral_corridor_english") with a corridor /
// engineering vocabulary lexicon that has zero overlap with the
// Indian-pilot bootstrap lexicons AND zero overlap with the noir
// urban tenant lexicon.
//
// Wires alongside the sci-fi-corridor-niche / sci-fi-corridor-style
// / sci-fi-corridor-axis-cell / T14-scifi-corridor-breach seed and
// composer tenants delivered in N23.2 and N23.3.
//
// Ns: cinema.roster.nativity-vocabulary.scifi-corridor

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Roster.V1;

public sealed class SciFiCorridorNativityVocabularyRegistry : INativityVocabularyRegistry
{
    public const string NeutralCorridorEnglishSlug = "neutral_corridor_english";

    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> _lex =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [NeutralCorridorEnglishSlug] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "corridor", "console", "blast-door", "klaxon", "steam", "airlock",
                "hatch", "visor", "jumpsuit", "drone", "relay", "breach",
                "hazard", "coolant", "engineer"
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
