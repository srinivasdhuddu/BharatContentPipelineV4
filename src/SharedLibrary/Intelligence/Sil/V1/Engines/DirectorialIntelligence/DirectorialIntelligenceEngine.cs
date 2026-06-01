// Bharat Cinema OS · Tier 6.14 — SIL Engine #5 of 6: DirectorialIntelligence.
//
// "Directorial weight" = (archetype-rasa alignment) × (archetype-ToD alignment).
// Captures the director's instinct for matching rasa to story-archetype and
// scheduling beats to the day's emotional clock (golden-hour reunion,
// dawn rise, midnight reckoning).
//
// Score formula:
//   rasaWeight    ∈ {1.0 primary, 0.6 secondary, 0.25 background}
//   distance      = min(|tod-ideal|, 24-|tod-ideal|) ∈ [0,12]
//   todAlignment  = 1 - distance/24                  ∈ [0.5, 1.0]
//   score         = clamp(rasaWeight · todAlignment, 0, 1)
//
// Per-archetype tables LOCKED below.
// Ns: cinema.sil.engine.directorial
// SilEngineId.DirectorialIntelligence = 5

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;

namespace SharedLibrary.Intelligence.Sil.V1.Engines.DirectorialIntelligence;

public static class DirectorialIntelligenceEngine
{
    public const string Ns = "cinema.sil.engine.directorial";

    public const double WeightPrimary    = 1.00;
    public const double WeightSecondary  = 0.60;
    public const double WeightBackground = 0.25;
    public const double TodAlignmentMin  = 0.50;
    public const double TodAlignmentMax  = 1.00;

    // --- Locked archetype tables -----------------------------------------
    private static readonly Dictionary<StoryArchetype, (EmotionFieldId[] Primary, EmotionFieldId[] Secondary, int IdealTod)> Table = new()
    {
        [StoryArchetype.Quest]       = (new[]{ EmotionFieldId.Vira },                        new[]{ EmotionFieldId.Adbhuta },   8),
        [StoryArchetype.Tragedy]     = (new[]{ EmotionFieldId.Karuna },                      new[]{ EmotionFieldId.Bhaya },    22),
        [StoryArchetype.Comedy]      = (new[]{ EmotionFieldId.Hasya },                       new[]{ EmotionFieldId.Shringara },14),
        [StoryArchetype.Redemption]  = (new[]{ EmotionFieldId.Shanta },                      new[]{ EmotionFieldId.Karuna },   18),
        [StoryArchetype.ComingOfAge] = (new[]{ EmotionFieldId.Adbhuta },                     new[]{ EmotionFieldId.Vira },     10),
        [StoryArchetype.Sacrifice]   = (new[]{ EmotionFieldId.Karuna, EmotionFieldId.Vira }, new[]{ EmotionFieldId.Shanta },   17),
        [StoryArchetype.Revenge]     = (new[]{ EmotionFieldId.Rudra },                       new[]{ EmotionFieldId.Vira },     23),
        [StoryArchetype.Reunion]     = (new[]{ EmotionFieldId.Shringara },                   new[]{ EmotionFieldId.Karuna },   18),
        [StoryArchetype.Discovery]   = (new[]{ EmotionFieldId.Adbhuta },                     new[]{ EmotionFieldId.Vira },     12),
        [StoryArchetype.Survival]    = (new[]{ EmotionFieldId.Bhaya },                       new[]{ EmotionFieldId.Vira },      5),
        [StoryArchetype.Fall]        = (new[]{ EmotionFieldId.Bhaya },                       new[]{ EmotionFieldId.Karuna },   20),
        [StoryArchetype.Rise]        = (new[]{ EmotionFieldId.Vira },                        new[]{ EmotionFieldId.Adbhuta },   6),
        [StoryArchetype.Reckoning]   = (new[]{ EmotionFieldId.Rudra },                       new[]{ EmotionFieldId.Bhaya },    19),
    };

    public static double RasaWeight(StoryArchetype arch, EmotionFieldId rasa)
    {
        var (primary, secondary, _) = Table[arch];
        if (Array.IndexOf(primary, rasa) >= 0) return WeightPrimary;
        if (Array.IndexOf(secondary, rasa) >= 0) return WeightSecondary;
        return WeightBackground;
    }

    public static int IdealTod(StoryArchetype arch) => Table[arch].IdealTod;

    public static double TodAlignment(StoryArchetype arch, int todOrdinal)
    {
        var ideal = IdealTod(arch);
        var raw = Math.Abs(todOrdinal - ideal);
        var dist = Math.Min(raw, 24 - raw); // circular distance over a 24-hour clock
        return 1.0 - (dist / 24.0);
    }

    public static SilEngineProposal Compose(
        RenderBeatDirective directive,
        string locationToken,
        int timeOfDayOrdinal,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(directive);
        if (string.IsNullOrWhiteSpace(locationToken))
            throw new InvalidOperationException(Reason("location-blank"));
        if (timeOfDayOrdinal < 0 || timeOfDayOrdinal > 23)
            throw new InvalidOperationException(Reason($"tod-ordinal-oor|{timeOfDayOrdinal}"));
        if (directive.RequiredRasas.Count == 0)
            throw new InvalidOperationException(Reason("no-required-rasa"));
        if (!Table.ContainsKey(directive.Archetype))
            throw new InvalidOperationException(Reason($"archetype-untracked|{(int)directive.Archetype}"));

        var todAlign = TodAlignment(directive.Archetype, timeOfDayOrdinal);

        var ranked = directive.RequiredRasas
            .Distinct()
            .Select(rasa =>
            {
                var rw = RasaWeight(directive.Archetype, rasa);
                var raw = rw * todAlign;
                var score = Clamp(raw, ShotProposal.ScoreMin, ShotProposal.ScoreMax);
                return (Rasa: rasa, RasaWeight: rw, Score: score);
            })
            .OrderByDescending(t => t.Score)
            .ThenBy(t => (int)t.Rasa)
            .ToList();

        var shots = new List<ShotProposal>(ranked.Count);
        for (int i = 0; i < ranked.Count; i++)
        {
            var (rasa, rw, score) = ranked[i];
            var rt = new[]
            {
                $"{Ns}/arch|{(int)directive.Archetype}|ideal-tod|{IdealTod(directive.Archetype)}|tod|{timeOfDayOrdinal}",
                $"{Ns}/rasa-weight|{rw.ToString("R", CultureInfo.InvariantCulture)}|tod-align|{todAlign.ToString("R", CultureInfo.InvariantCulture)}",
                $"{Ns}/score|{score.ToString("R", CultureInfo.InvariantCulture)}|rank|{i}|rasa|{(int)rasa}",
            };
            shots.Add(new ShotProposal(
                Schema:           ShotProposal.SchemaTag,
                ShotIndex:        i,
                LocationToken:    locationToken,
                TimeOfDayOrdinal: timeOfDayOrdinal,
                DominantRasa:     rasa,
                Score:            score,
                ReasonTrace:      rt));
        }

        ShotProposal? counter = null;
        if (directive.ProhibitedRasas.Count > 0)
        {
            var altRasa = directive.ProhibitedRasas.OrderBy(r => (int)r).First();
            counter = new ShotProposal(
                Schema:           ShotProposal.SchemaTag,
                ShotIndex:        -1,
                LocationToken:    locationToken,
                TimeOfDayOrdinal: timeOfDayOrdinal,
                DominantRasa:     altRasa,
                Score:            0.0,
                ReasonTrace:      new[]
                {
                    $"{Ns}/counterfactual|prohibited-rasa|{(int)altRasa}|archetype|{(int)directive.Archetype}",
                    $"{Ns}/counterfactual|score|0",
                    $"{Ns}/counterfactual|reject-reason|directive-prohibited",
                });
        }

        var engineReason = new[]
        {
            $"{Ns}/archetype|{(int)directive.Archetype}|tod-align|{todAlign.ToString("R", CultureInfo.InvariantCulture)}",
            $"{Ns}/required-count|{ranked.Count}|location|{locationToken}",
            $"{Ns}/weight-primary|{WeightPrimary.ToString("R", CultureInfo.InvariantCulture)}|secondary|{WeightSecondary.ToString("R", CultureInfo.InvariantCulture)}|background|{WeightBackground.ToString("R", CultureInfo.InvariantCulture)}",
        };

        return SilEngineProposalSigner.Mint(
            engine:           SilEngineId.DirectorialIntelligence,
            ns:               Ns,
            ranked:           shots,
            counterfactual:   counter,
            reasonTrace:      engineReason,
            d: d, eExp: eExp, n: n);
    }

    private static double Clamp(double v, double lo, double hi) =>
        v < lo ? lo : v > hi ? hi : v;

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
