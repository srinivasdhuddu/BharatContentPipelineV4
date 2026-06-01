// Bharat Cinema OS · Tier 6.13 — SIL Engine #4 of 6: SoulRhythm.
//
// Bridges SIL → Tier 6.8 RagaCatalogue (17-lane signature raga set).
// For a given NativityLane the lane's signature raga supplies (a) a
// mood family and (b) a scale-tone count which together drive the
// "soul rhythm" score per required-rasa shot.
//
// Score formula (closed-form, deterministic):
//   pulse_density = scaleToneCount / RagaEntry.ScaleToneMax    // ∈ (0,1]
//   affinity      = MoodRasaAffinity(raga.MoodFamily, shot.Rasa) ∈ [0.3, 1.0]
//   score         = clamp(pulse_density · affinity, 0, 1)
//
// Affinity rules:
//   Bhakti     → Karuna/Shanta/Shringara                  : 1.00
//   Karuna     → Karuna                                   : 1.00
//   Veera      → Vira/Rudra/Bhaya                         : 1.00
//   Shringara  → Shringara/Adbhuta                        : 1.00
//   Adbhuta    → Adbhuta/Vira                             : 1.00
//   Shanta     → Shanta/Karuna/Shringara                  : 1.00
//   any non-listed pairing                                : 0.30 (floor)
//
// Sorted DESCENDING by score, rasa-ordinal tie-break ascending.
// Counterfactual: first prohibited rasa → mood-against-affinity (0.30).
//
// Refuses unverified catalogue (fail-closed). Reuses Tier 4.4
// SilEngineProposalSigner contract (Law-15 additive).
//
// Ns: cinema.sil.engine.soul-rhythm
// SilEngineId.SoulRhythm = 4

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Bse.V1.Raga;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;

namespace SharedLibrary.Intelligence.Sil.V1.Engines.SoulRhythm;

public static class SoulRhythmEngine
{
    public const string Ns = "cinema.sil.engine.soul-rhythm";

    public const double AffinityFloor = 0.30;
    public const double AffinityFull = 1.00;

    public static double MoodRasaAffinity(RagaMoodFamily mood, EmotionFieldId rasa) => (mood, rasa) switch
    {
        (RagaMoodFamily.Bhakti,    EmotionFieldId.Karuna)    => AffinityFull,
        (RagaMoodFamily.Bhakti,    EmotionFieldId.Shanta)    => AffinityFull,
        (RagaMoodFamily.Bhakti,    EmotionFieldId.Shringara) => AffinityFull,
        (RagaMoodFamily.Karuna,    EmotionFieldId.Karuna)    => AffinityFull,
        (RagaMoodFamily.Veera,     EmotionFieldId.Vira)      => AffinityFull,
        (RagaMoodFamily.Veera,     EmotionFieldId.Rudra)     => AffinityFull,
        (RagaMoodFamily.Veera,     EmotionFieldId.Bhaya)     => AffinityFull,
        (RagaMoodFamily.Shringara, EmotionFieldId.Shringara) => AffinityFull,
        (RagaMoodFamily.Shringara, EmotionFieldId.Adbhuta)   => AffinityFull,
        (RagaMoodFamily.Adbhuta,   EmotionFieldId.Adbhuta)   => AffinityFull,
        (RagaMoodFamily.Adbhuta,   EmotionFieldId.Vira)      => AffinityFull,
        (RagaMoodFamily.Shanta,    EmotionFieldId.Shanta)    => AffinityFull,
        (RagaMoodFamily.Shanta,    EmotionFieldId.Karuna)    => AffinityFull,
        (RagaMoodFamily.Shanta,    EmotionFieldId.Shringara) => AffinityFull,
        _                                                    => AffinityFloor,
    };

    public static SilEngineProposal Compose(
        RenderBeatDirective directive,
        NativityLane lane,
        RagaCatalogue catalogue,
        string locationToken,
        int timeOfDayOrdinal,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(directive);
        ArgumentNullException.ThrowIfNull(catalogue);
        if (string.IsNullOrWhiteSpace(locationToken))
            throw new InvalidOperationException(Reason("location-blank"));
        if (timeOfDayOrdinal < 0 || timeOfDayOrdinal > 23)
            throw new InvalidOperationException(Reason($"tod-ordinal-oor|{timeOfDayOrdinal}"));
        if (!Enum.IsDefined(typeof(NativityLane), lane))
            throw new InvalidOperationException(Reason("lane-undef"));
        if (directive.RequiredRasas.Count == 0)
            throw new InvalidOperationException(Reason("no-required-rasa"));

        if (!RagaCatalogueSigner.Verify(catalogue, eExp, n))
            throw new InvalidOperationException(Reason("catalogue-unverified"));

        var raga = RagaCatalogueSigner.LookupRaga(catalogue, lane);
        var mood = (RagaMoodFamily)raga.MoodFamilyOrdinal;
        var pulseDensity = (double)raga.ScaleCents.Length / RagaEntry.ScaleToneMax;

        var ranked = directive.RequiredRasas
            .Distinct()
            .Select(rasa =>
            {
                var aff = MoodRasaAffinity(mood, rasa);
                var raw = pulseDensity * aff;
                var score = Clamp(raw, ShotProposal.ScoreMin, ShotProposal.ScoreMax);
                return (Rasa: rasa, Affinity: aff, Score: score);
            })
            .OrderByDescending(t => t.Score)
            .ThenBy(t => (int)t.Rasa)
            .ToList();

        var shots = new List<ShotProposal>(ranked.Count);
        for (int i = 0; i < ranked.Count; i++)
        {
            var (rasa, aff, score) = ranked[i];
            var rt = new[]
            {
                $"{Ns}/raga|{raga.RagaName}|mood|{raga.MoodFamilyTag}|tones|{raga.ScaleCents.Length}",
                $"{Ns}/pulse-density|{pulseDensity.ToString("R", CultureInfo.InvariantCulture)}|affinity|{aff.ToString("R", CultureInfo.InvariantCulture)}",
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
                    $"{Ns}/counterfactual|raga-mood|{raga.MoodFamilyTag}|opposes-rasa|{(int)altRasa}",
                    $"{Ns}/counterfactual|score|0",
                    $"{Ns}/counterfactual|reject-reason|directive-prohibited",
                });
        }

        var engineReason = new[]
        {
            $"{Ns}/catalogue-cid|{catalogue.CatalogueHashBlake2b}",
            $"{Ns}/lane|{(int)lane}|raga|{raga.RagaName}|mood-ordinal|{raga.MoodFamilyOrdinal}",
            $"{Ns}/location|{locationToken}|tod|{timeOfDayOrdinal}|required-count|{ranked.Count}",
        };

        return SilEngineProposalSigner.Mint(
            engine:           SilEngineId.SoulRhythm,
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
