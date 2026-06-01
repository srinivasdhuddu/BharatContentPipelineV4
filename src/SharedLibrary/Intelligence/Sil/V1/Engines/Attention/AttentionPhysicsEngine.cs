// Bharat Cinema OS · Tier 6.11 — SIL Engine #2 of 6: AttentionPhysics.
//
// Closed-form attention-mass ranker. Pure-static, deterministic.
// Distinct from EmotionalTopology (Engine #1): ranks required rasas in
// DESCENDING enum order (i.e., later/heavier rasas dominate attention)
// and modulates each shot's score by a camera-grammar weight argument.
//
// attention_mass[i] = clamp((N - i) / N * (1 + 0.5 * cameraGrammarWeight),
//                           ShotProposal.ScoreMin, ShotProposal.ScoreMax)
// where shots are ordered by descending rasa ordinal.
//
// Counterfactual: attention redirected to the FIRST PROHIBITED rasa
// (if any), illustrating the shot the engine refused to highlight.
//
// Ns: cinema.sil.engine.attention
// Bundle-compatible: emits a SilEngineProposal signed by
// SilEngineProposalSigner (same contract as Engine #1).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.NarrativeKernel.V1;

namespace SharedLibrary.Intelligence.Sil.V1.Engines.Attention;

public static class AttentionPhysicsEngine
{
    public const string Ns = "cinema.sil.engine.attention";

    public const double CameraGrammarWeightMin = 0.0;
    public const double CameraGrammarWeightMax = 1.0;
    public const double CameraGrammarGainCoefficient = 0.5;

    public static SilEngineProposal Compose(
        RenderBeatDirective directive,
        string locationToken,
        int timeOfDayOrdinal,
        double cameraGrammarWeight,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(directive);
        if (string.IsNullOrWhiteSpace(locationToken))
            throw new InvalidOperationException(Reason("location-blank"));
        if (timeOfDayOrdinal < 0 || timeOfDayOrdinal > 23)
            throw new InvalidOperationException(Reason($"tod-ordinal-oor|{timeOfDayOrdinal}"));
        if (double.IsNaN(cameraGrammarWeight) || double.IsInfinity(cameraGrammarWeight))
            throw new InvalidOperationException(Reason("cam-weight-non-finite"));
        if (cameraGrammarWeight < CameraGrammarWeightMin || cameraGrammarWeight > CameraGrammarWeightMax)
            throw new InvalidOperationException(Reason($"cam-weight-oor|{cameraGrammarWeight}"));
        if (directive.RequiredRasas.Count == 0)
            throw new InvalidOperationException(Reason("no-required-rasa"));

        // Distinct from EmotionalTopology: DESCENDING rasa ordinal sort.
        var sorted = directive.RequiredRasas.OrderByDescending(r => (int)r).ToArray();
        var n_ = sorted.Length;
        var gain = 1.0 + CameraGrammarGainCoefficient * cameraGrammarWeight;
        var shots = new List<ShotProposal>(n_);
        for (int i = 0; i < n_; i++)
        {
            var rasa = sorted[i];
            var raw = (double)(n_ - i) / n_ * gain;
            var score = Clamp(raw, ShotProposal.ScoreMin, ShotProposal.ScoreMax);
            var rt = new[]
            {
                $"{Ns}/attention-rasa|{(int)rasa}",
                $"{Ns}/rank-desc|{i}|of|{n_}",
                $"{Ns}/score-derive|raw|{raw.ToString("R", CultureInfo.InvariantCulture)}|cam-gain|{gain.ToString("R", CultureInfo.InvariantCulture)}",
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
                    $"{Ns}/counterfactual|attention-redirect|prohibited-rasa|{(int)altRasa}",
                    $"{Ns}/counterfactual|score|0",
                    $"{Ns}/counterfactual|reject-reason|directive-prohibited",
                });
        }

        var engineReason = new[]
        {
            $"{Ns}/directive-cid|{directive.ContentIdBlake2b}",
            $"{Ns}/required-count|{n_}",
            $"{Ns}/cam-weight|{cameraGrammarWeight.ToString("R", CultureInfo.InvariantCulture)}|gain|{gain.ToString("R", CultureInfo.InvariantCulture)}",
        };

        return SilEngineProposalSigner.Mint(
            engine:           SilEngineId.AttentionPhysics,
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
