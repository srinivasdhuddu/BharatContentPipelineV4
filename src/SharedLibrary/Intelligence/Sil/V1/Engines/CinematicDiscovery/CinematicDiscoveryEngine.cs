// Bharat Cinema OS · Tier 6.15 — SIL Engine #6 of 6: CinematicDiscovery.
//
// Bridges SIL → Tier 6.4 VfxDiscoveryLoop. The discovery loop emits a
// signed proposal carrying ΔHalo/ΔFlame/ΔStorm novelty deltas. This
// engine maps each required rasa to a symbol class (same Tier 6.12 map)
// and scores by:
//   base = 0.50
//   raw  = base + Δ_for_symbol_class
//   score = clamp(raw, 0, 1)
//
// Surfacing shots the curated lexicon could not predict.
//
// Fail-closed on unverified VfxDiscoveryProposal (Vow-4 — forgery
// cannot dictate SIL ranking). Reuses Tier 4.4 SilEngineProposalSigner
// (Law-15 additive).
//
// Ns: cinema.sil.engine.cinematic-discovery
// SilEngineId.CinematicDiscovery = 6

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Rvi.V1.Symbolic;
using SharedLibrary.Intelligence.Runtime.VfxDiscovery.V1;

namespace SharedLibrary.Intelligence.Sil.V1.Engines.CinematicDiscovery;

public static class CinematicDiscoveryEngine
{
    public const string Ns = "cinema.sil.engine.cinematic-discovery";

    public const double BaseScore = 0.50;

    public static VfxSymbolCode MapRasaToSymbol(EmotionFieldId rasa) => rasa switch
    {
        EmotionFieldId.Adbhuta   => VfxSymbolCode.SacredFlame,
        EmotionFieldId.Karuna    => VfxSymbolCode.DivineHalo,
        EmotionFieldId.Shanta    => VfxSymbolCode.DivineHalo,
        EmotionFieldId.Shringara => VfxSymbolCode.DivineHalo,
        EmotionFieldId.Rudra     => VfxSymbolCode.WrathStorm,
        EmotionFieldId.Vira      => VfxSymbolCode.WrathStorm,
        EmotionFieldId.Bhaya     => VfxSymbolCode.WrathStorm,
        EmotionFieldId.Hasya     => VfxSymbolCode.SacredFlame,
        EmotionFieldId.Bibhatsa  => VfxSymbolCode.SacredFlame,
        _                        => VfxSymbolCode.DivineHalo,
    };

    public static double DeltaFor(VfxDiscoveryProposal proposal, VfxSymbolCode code) => code switch
    {
        VfxSymbolCode.DivineHalo  => proposal.DeltaHalo,
        VfxSymbolCode.SacredFlame => proposal.DeltaFlame,
        VfxSymbolCode.WrathStorm  => proposal.DeltaStorm,
        _ => 0.0,
    };

    public static SilEngineProposal Compose(
        RenderBeatDirective directive,
        NativityLane lane,
        VfxDiscoveryProposal discovery,
        string locationToken,
        int timeOfDayOrdinal,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(directive);
        ArgumentNullException.ThrowIfNull(discovery);
        if (string.IsNullOrWhiteSpace(locationToken))
            throw new InvalidOperationException(Reason("location-blank"));
        if (timeOfDayOrdinal < 0 || timeOfDayOrdinal > 23)
            throw new InvalidOperationException(Reason($"tod-ordinal-oor|{timeOfDayOrdinal}"));
        if (!Enum.IsDefined(typeof(NativityLane), lane))
            throw new InvalidOperationException(Reason("lane-undef"));
        if (directive.RequiredRasas.Count == 0)
            throw new InvalidOperationException(Reason("no-required-rasa"));
        if (!VfxDiscoveryLoop.Verify(discovery, eExp, n))
            throw new InvalidOperationException(Reason("discovery-unverified"));
        if (!string.Equals(discovery.LaneTag, lane.Tag(), StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"discovery-lane-mismatch|{discovery.LaneTag}|{lane.Tag()}"));

        var ranked = directive.RequiredRasas
            .Distinct()
            .Select(rasa =>
            {
                var code = MapRasaToSymbol(rasa);
                var delta = DeltaFor(discovery, code);
                var raw = BaseScore + delta;
                var score = Clamp(raw, ShotProposal.ScoreMin, ShotProposal.ScoreMax);
                return (Rasa: rasa, Code: code, Delta: delta, Score: score);
            })
            .OrderByDescending(t => t.Score)
            .ThenBy(t => (int)t.Rasa)
            .ToList();

        var shots = new List<ShotProposal>(ranked.Count);
        for (int i = 0; i < ranked.Count; i++)
        {
            var (rasa, code, delta, score) = ranked[i];
            var rt = new[]
            {
                $"{Ns}/symbol|{(int)code}|delta|{delta.ToString("R", CultureInfo.InvariantCulture)}",
                $"{Ns}/novelty|{discovery.NoveltyScore.ToString("R", CultureInfo.InvariantCulture)}|base|{BaseScore.ToString("R", CultureInfo.InvariantCulture)}",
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
            var altCode = MapRasaToSymbol(altRasa);
            counter = new ShotProposal(
                Schema:           ShotProposal.SchemaTag,
                ShotIndex:        -1,
                LocationToken:    locationToken,
                TimeOfDayOrdinal: timeOfDayOrdinal,
                DominantRasa:     altRasa,
                Score:            0.0,
                ReasonTrace:      new[]
                {
                    $"{Ns}/counterfactual|prohibited-rasa|{(int)altRasa}|mapped-symbol|{(int)altCode}",
                    $"{Ns}/counterfactual|score|0",
                    $"{Ns}/counterfactual|reject-reason|directive-prohibited",
                });
        }

        var engineReason = new[]
        {
            $"{Ns}/discovery-cid|{discovery.ProposalHashBlake2b}|beat|{discovery.BeatId}",
            $"{Ns}/lane|{(int)lane}|location|{locationToken}|tod|{timeOfDayOrdinal}",
            $"{Ns}/required-count|{ranked.Count}|novelty|{discovery.NoveltyScore.ToString("R", CultureInfo.InvariantCulture)}",
        };

        return SilEngineProposalSigner.Mint(
            engine:           SilEngineId.CinematicDiscovery,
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
