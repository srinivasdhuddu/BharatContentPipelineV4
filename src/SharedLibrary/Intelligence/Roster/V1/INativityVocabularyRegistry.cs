// Bharat Cinema OS · N22 Wave N22.2 — Universal Nativity Vocabulary
// Registry seam.
//
// Closes substrate hardcoding gap D5 (named in N20 handback): the
// asset-factory `HeuristicNativityGuard` previously inlined a
// per-nativity vocabulary dictionary keyed by nativity slug
// ("indian_rural" / "indian_urban" / "indian_mythic"). That meant a
// substrate file carried literal pilot character-family tokens
// and the guard was architecturally locked to the Indian-roots pilot.
//
// This seam moves the vocabulary lookup behind an interface so:
//   - the substrate (`HeuristicNativityGuard`) becomes universal,
//   - the pilot vocabulary lives in a bootstrap-distribution
//     registry (`BharatBootstrapNativityVocabularyRegistry`),
//   - any new tenant (e.g. noir-urban, arctic-survival, sci-fi
//     corridor) ships its own registry without editing substrate.
//
// Contract: `TryGetLexicon(nativitySlug, out vocab)` returns true
// and a non-null case-insensitive set when the registry knows the
// slug; false otherwise. The guard treats false as
// "unknown-nativity" with a smoothed pass-through score (matches
// pre-N22 behaviour byte-identical when the bootstrap registry is
// used).
//
// Ns: cinema.roster.nativity-vocabulary

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Roster.V1;

public interface INativityVocabularyRegistry
{
    /// <summary>Total number of declared nativity slugs.</summary>
    int Count { get; }

    /// <summary>All declared nativity slugs (e.g. "indian_rural").</summary>
    IReadOnlyCollection<string> AllNativitySlugs { get; }

    /// <summary>
    /// Look up the case-insensitive token set for a nativity slug.
    /// Returns true and a non-null set when the slug is known;
    /// false (with <paramref name="vocabulary"/> set to null)
    /// otherwise.
    /// </summary>
    bool TryGetLexicon(string nativitySlug, out IReadOnlySet<string>? vocabulary);
}

/// <summary>
/// Empty registry: knows zero nativity slugs. Useful as a
/// fall-through default in tests that want every nativity to be
/// treated as "unknown".
/// </summary>
public sealed class NullNativityVocabularyRegistry : INativityVocabularyRegistry
{
    public int Count => 0;
    public IReadOnlyCollection<string> AllNativitySlugs { get; } = Array.Empty<string>();
    public bool TryGetLexicon(string nativitySlug, out IReadOnlySet<string>? vocabulary)
    {
        vocabulary = null;
        return false;
    }
}
