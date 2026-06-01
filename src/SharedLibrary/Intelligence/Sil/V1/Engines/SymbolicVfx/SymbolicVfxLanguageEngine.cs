// Bharat Cinema OS · Tier 6.12 — SIL Engine #3 of 6: SymbolicVfxLanguage.
//
// Bridges SIL (Tier 4.4 substrate) to the Tier 6.3 VfxSymbolicLexicon
// (51 entries = 17 lanes × 3 symbols). For a given NativityLane and a
// signed directive, each required-rasa shot is ranked by the matching
// lexicon entry's BaseStrength (i.e., symbolic affordance per culture).
//
// Rasa → primary-symbol map (lane-invariant, deterministic):
//   Adbhuta (wonder)            → SacredFlame   (awe axis)
//   Karuna  (compassion/grief)  → DivineHalo    (divinity axis)
//   Shanta  (peace)             → DivineHalo
//   Bhakti-adjacent (Shringara) → DivineHalo
//   Raudra (anger), Vira (heroism), Bhayanaka (fear) → WrathStorm
//   Hasya  (mirth), Bibhatsa (disgust)              → SacredFlame
//
// Engine score per shot = lexicon entry's BaseStrength for the lane +
// mapped symbol. Sorted DESCENDING by score (so heaviest symbolic
// affordance ranks first; matches Engine #2 AttentionPhysics
// descending convention). Stable ordinal tie-break by rasa ordinal.
//
// Refuses unverified lexicon (fail-closed: forged lexicon cannot
// dictate SIL ranking).
//
// Ns: cinema.sil.engine.symbolic-vfx

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;
using SharedLibrary.Intelligence.Rvi.V1.Symbolic;

namespace SharedLibrary.Intelligence.Sil.V1.Engines.SymbolicVfx;

public static class SymbolicVfxLanguageEngine
{
    public const string Ns = "cinema.sil.engine.symbolic-vfx";

    public static VfxSymbolCode MapRasaToSymbol(EmotionFieldId rasa) => rasa switch
    {
        EmotionFieldId.Adbhuta    => VfxSymbolCode.SacredFlame,
        EmotionFieldId.Karuna     => VfxSymbolCode.DivineHalo,
        EmotionFieldId.Shanta     => VfxSymbolCode.DivineHalo,
        EmotionFieldId.Shringara  => VfxSymbolCode.DivineHalo,
        EmotionFieldId.Rudra      => VfxSymbolCode.WrathStorm,
        EmotionFieldId.Vira       => VfxSymbolCode.WrathStorm,
        EmotionFieldId.Bhaya      => VfxSymbolCode.WrathStorm,
        EmotionFieldId.Hasya      => VfxSymbolCode.SacredFlame,
        EmotionFieldId.Bibhatsa   => VfxSymbolCode.SacredFlame,
        _                         => VfxSymbolCode.DivineHalo,
    };

    public static SilEngineProposal Compose(
        RenderBeatDirective directive,
        NativityLane lane,
        VfxSymbolicLexicon lexicon,
        string locationToken,
        int timeOfDayOrdinal,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(directive);
        ArgumentNullException.ThrowIfNull(lexicon);
        if (string.IsNullOrWhiteSpace(locationToken))
            throw new InvalidOperationException(Reason("location-blank"));
        if (timeOfDayOrdinal < 0 || timeOfDayOrdinal > 23)
            throw new InvalidOperationException(Reason($"tod-ordinal-oor|{timeOfDayOrdinal}"));
        if (!Enum.IsDefined(typeof(NativityLane), lane))
            throw new InvalidOperationException(Reason("lane-undef"));
        if (directive.RequiredRasas.Count == 0)
            throw new InvalidOperationException(Reason("no-required-rasa"));

        if (!VfxSymbolicLexiconSigner.Verify(lexicon, eExp, n))
            throw new InvalidOperationException(Reason("lexicon-unverified"));

        // Index lexicon by (lane, symbol) for O(1) lookup.
        var laneOrd = (int)lane;
        var laneEntries = lexicon.Entries.Where(e => e.LaneOrdinal == laneOrd).ToList();
        if (laneEntries.Count != 3)
            throw new InvalidOperationException(Reason($"lexicon-lane-incomplete|{laneEntries.Count}"));

        // Compute per-rasa (symbol, score) then sort descending by score,
        // tie-break by ascending rasa ordinal (deterministic).
        var ranked = directive.RequiredRasas
            .Distinct()
            .Select(rasa =>
            {
                var sym = MapRasaToSymbol(rasa);
                var entry = laneEntries.First(e => e.SymbolOrdinal == (int)sym);
                return (Rasa: rasa, Symbol: sym, Score: entry.BaseStrength, Threshold: entry.ActivationThreshold);
            })
            .OrderByDescending(t => t.Score)
            .ThenBy(t => (int)t.Rasa)
            .ToList();

        var shots = new List<ShotProposal>(ranked.Count);
        for (int i = 0; i < ranked.Count; i++)
        {
            var (rasa, sym, score, threshold) = ranked[i];
            var rt = new[]
            {
                $"{Ns}/rasa-to-symbol|{(int)rasa}|{(int)sym}",
                $"{Ns}/lane|{laneOrd}|base-strength|{score.ToString("R", CultureInfo.InvariantCulture)}",
                $"{Ns}/threshold|{threshold.ToString("R", CultureInfo.InvariantCulture)}|rank|{i}",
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
            var altSym  = MapRasaToSymbol(altRasa);
            counter = new ShotProposal(
                Schema:           ShotProposal.SchemaTag,
                ShotIndex:        -1,
                LocationToken:    locationToken,
                TimeOfDayOrdinal: timeOfDayOrdinal,
                DominantRasa:     altRasa,
                Score:            0.0,
                ReasonTrace:      new[]
                {
                    $"{Ns}/counterfactual|symbol-suppressed|{(int)altSym}|rasa|{(int)altRasa}",
                    $"{Ns}/counterfactual|score|0",
                    $"{Ns}/counterfactual|reject-reason|directive-prohibited",
                });
        }

        var engineReason = new[]
        {
            $"{Ns}/lexicon-cid|{lexicon.ManifestHashBlake2b}",
            $"{Ns}/lane|{laneOrd}|required-count|{ranked.Count}",
            $"{Ns}/location|{locationToken}|tod|{timeOfDayOrdinal}",
        };

        return SilEngineProposalSigner.Mint(
            engine:           SilEngineId.SymbolicVfxLanguage,
            ns:               Ns,
            ranked:           shots,
            counterfactual:   counter,
            reasonTrace:      engineReason,
            d: d, eExp: eExp, n: n);
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
