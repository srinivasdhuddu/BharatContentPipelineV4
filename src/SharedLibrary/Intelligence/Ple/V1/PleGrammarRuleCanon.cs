// Bharat Cinema OS · Tier 7.5 · PLE E40 grammar rule canon (per nativity lane).
// Locked in code. Stage-1 minimal but real — 4 rules per lane:
//   - word-order (SOV/SVO)
//   - noun-genders (count)
//   - verb-tenses (count)
//   - sandhi-joiners (count)
// All 17 lanes covered. Values sourced from standard linguistic typology
// (Dravidian SOV/3-tense; Indo-Aryan SOV/3-tense; Sanskrit SOV/6-tense;
// English-IN SVO/3-tense). Numbers are deliberately conservative and
// deterministic so the audit is reproducible without external lookups.

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.Cinema.V1;

namespace SharedLibrary.Intelligence.Ple.V1;

public static class PleGrammarRuleCanon
{
    private sealed record Spec(string WordOrder, int Genders, int Tenses, int Sandhi);

    private static readonly IReadOnlyDictionary<NativityLane, Spec> Map =
        new Dictionary<NativityLane, Spec>
        {
            [NativityLane.N01Telugu]     = new("SOV", 3, 3,  6),
            [NativityLane.N02Hindi]      = new("SOV", 2, 3,  4),
            [NativityLane.N03Tamil]      = new("SOV", 3, 3,  5),
            [NativityLane.N04Kannada]    = new("SOV", 3, 3,  6),
            [NativityLane.N05Malayalam]  = new("SOV", 3, 3,  5),
            [NativityLane.N06Marathi]    = new("SOV", 3, 3,  4),
            [NativityLane.N07Bengali]    = new("SOV", 2, 3,  4),
            [NativityLane.N08Gujarati]   = new("SOV", 3, 3,  4),
            [NativityLane.N09Punjabi]    = new("SOV", 2, 3,  3),
            [NativityLane.N10Odia]       = new("SOV", 2, 3,  4),
            [NativityLane.N11Assamese]   = new("SOV", 2, 3,  3),
            [NativityLane.N12EnglishIN]  = new("SVO", 2, 3,  2),
            [NativityLane.N13Sanskrit]   = new("SOV", 3, 6, 10),
            [NativityLane.N14Urdu]       = new("SOV", 2, 3,  3),
            [NativityLane.N15Bhojpuri]   = new("SOV", 2, 3,  3),
            [NativityLane.N16Sinhala]    = new("SOV", 2, 3,  3),
            [NativityLane.N17Nepali]     = new("SOV", 3, 3,  3),
        };

    public static IReadOnlyList<PleGrammarRule> Rules(NativityLane lane)
    {
        if (!Map.TryGetValue(lane, out var s))
            throw new InvalidOperationException($"cinema.ple.grammar.audit.v1/lane-unknown:{lane}");
        return new[]
        {
            new PleGrammarRule("word-order",     1, s.WordOrder,      1),
            new PleGrammarRule("noun-genders",   2, s.Genders.ToString(System.Globalization.CultureInfo.InvariantCulture), s.Genders),
            new PleGrammarRule("verb-tenses",    3, s.Tenses.ToString(System.Globalization.CultureInfo.InvariantCulture),  s.Tenses),
            new PleGrammarRule("sandhi-joiners", 4, s.Sandhi.ToString(System.Globalization.CultureInfo.InvariantCulture),  s.Sandhi),
        };
    }
}
