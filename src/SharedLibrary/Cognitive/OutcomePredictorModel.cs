using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 8 — Outcome Prediction.
///
/// Pure deterministic predictor of (predictedRetention, predictedShares,
/// predictedQuality) from upstream pipeline hashes + audience tag. No
/// real ML; weights are frozen, derived from Blake2b("VL.cog.cil.outcome|<seed>")
/// so they round-trip across runs and the model version captures them.
///
/// Audiences: family / learner / fan. Each audience has its own
/// reweighting of the 32 features, so swapping audience produces a
/// different score (which is what makes counterfactuals meaningful).
/// </summary>
public sealed record OutcomeInput(
    string RecipeHash,
    string MultilingualHash,
    string ParallaxHash,
    string CinematicHash,
    string Audience);

public sealed record EngagementScore(
    double PredictedRetention,
    double PredictedShares,
    double PredictedQuality);

public static class OutcomeAudiences
{
    public static readonly string[] All = { "family", "learner", "fan" };
}

/// <summary>Linear-head outcome predictor with frozen, version-pinned weights.</summary>
public sealed class OutcomePredictorModel : ICognitiveModel<OutcomeInput, EngagementScore>
{
    private const string Ns = "VL.cog.cil.outcome";
    private const int F = 32;
    private readonly long _trainedOnSeed;
    private readonly Dictionary<string, double[]> _retentionW;
    private readonly Dictionary<string, double[]> _sharesW;
    private readonly Dictionary<string, double[]> _qualityW;

    public CognitiveModelVersion Version { get; }

    public OutcomePredictorModel(string semVer = "1.0.0", long trainedOnSeed = 0L)
    {
        _trainedOnSeed = trainedOnSeed;
        _retentionW = new Dictionary<string, double[]>();
        _sharesW = new Dictionary<string, double[]>();
        _qualityW = new Dictionary<string, double[]>();
        foreach (var aud in OutcomeAudiences.All)
        {
            _retentionW[aud] = DerivedWeights($"retention|{aud}|{trainedOnSeed}");
            _sharesW[aud]    = DerivedWeights($"shares|{aud}|{trainedOnSeed}");
            _qualityW[aud]   = DerivedWeights($"quality|{aud}|{trainedOnSeed}");
        }
        // WeightsHash digests every weight vector so swapping any
        // audience-specific head changes the model identity.
        var hb = new StringBuilder();
        foreach (var aud in OutcomeAudiences.All)
        {
            hb.Append(aud).Append('|');
            hb.Append(string.Join(',', _retentionW[aud].Select(d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
            hb.Append(';');
            hb.Append(string.Join(',', _sharesW[aud].Select(d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
            hb.Append(';');
            hb.Append(string.Join(',', _qualityW[aud].Select(d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
            hb.Append('\n');
        }
        var digest = Blake2bHash.Hash(Encoding.UTF8.GetBytes(hb.ToString()), 16);
        Version = new CognitiveModelVersion("outcome-predictor", semVer, Convert.ToHexString(digest.Digest), trainedOnSeed);
    }

    public byte[] CanonicalInput(OutcomeInput input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        var stable = new
        {
            recipeHash = input.RecipeHash ?? "",
            multilingualHash = input.MultilingualHash ?? "",
            parallaxHash = input.ParallaxHash ?? "",
            cinematicHash = input.CinematicHash ?? "",
            audience = input.Audience ?? "",
        };
        return JsonSerializer.SerializeToUtf8Bytes(stable, new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
    }

    /// <summary>Score the input against EVERY audience and return the
    /// per-audience rankings. The bus picks the top-1; counterfactual
    /// = top-2 by the same scoring rule.</summary>
    public IReadOnlyList<CognitiveCandidate<EngagementScore>> Score(OutcomeInput input, long seed)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (string.IsNullOrEmpty(input.RecipeHash)) throw new ArgumentException("recipeHash required.", nameof(input));
        if (string.IsNullOrEmpty(input.CinematicHash)) throw new ArgumentException("cinematicHash required.", nameof(input));

        // Feature vector = 32 features in [-1,1] derived from the
        // concatenated upstream hashes + seed. Same hashes ⇒ same features.
        var features = ExtractFeatures(input, seed);

        var cands = new List<CognitiveCandidate<EngagementScore>>(OutcomeAudiences.All.Length);
        foreach (var aud in OutcomeAudiences.All)
        {
            // If the caller supplied an explicit audience, keep its
            // score; for the others we still produce candidates so the
            // counterfactual is meaningful.
            double r = Sigmoid(Dot(features, _retentionW[aud]));
            double s = Sigmoid(Dot(features, _sharesW[aud]));
            double q = Sigmoid(Dot(features, _qualityW[aud]));
            // Composite score: retention dominates, then quality, then shares.
            double composite = 0.5 * r + 0.3 * q + 0.2 * s;
            // The CILBus picks Top by max-score. We want the caller-
            // supplied audience to be the Top, with the other audiences
            // as counterfactuals — that is the semantic of "score for
            // this audience, and tell me how it would have looked for
            // the others". So the requested audience gets a +1 boost
            // that guarantees it wins ranking; the underlying engagement
            // triple is unchanged and remains comparable across runs.
            double busScore = composite + (string.Equals(aud, input.Audience, StringComparison.Ordinal) ? 1.0 : 0.0);
            var es = new EngagementScore(r, s, q);
            cands.Add(new CognitiveCandidate<EngagementScore>(
                Value: es,
                Score: busScore,
                Reasons: new[]
                {
                    $"{Ns}.engagement audience={aud} retention={r:F4} shares={s:F4} quality={q:F4} composite={composite:F4}",
                }));
        }
        return cands;
    }

    private double[] ExtractFeatures(OutcomeInput input, long seed)
    {
        // Concat hashes + seed -> Blake2b 32 bytes -> map each byte
        // to [-1,1] linearly. Pure / deterministic.
        var concat = $"{input.RecipeHash}|{input.MultilingualHash ?? ""}|{input.ParallaxHash ?? ""}|{input.CinematicHash}|seed={seed}";
        var d = Blake2bHash.Hash(Encoding.UTF8.GetBytes(concat), F);
        var features = new double[F];
        for (int i = 0; i < F; i++)
            features[i] = (d.Digest[i] / 127.5) - 1.0;
        return features;
    }

    private double[] DerivedWeights(string token)
    {
        var d = Blake2bHash.Hash(Encoding.UTF8.GetBytes($"{Ns}|{token}"), F);
        var w = new double[F];
        // Map to roughly [-0.5, 0.5] so that pre-sigmoid sums stay
        // bounded and the sigmoid output is sensitive but never saturated.
        for (int i = 0; i < F; i++) w[i] = ((d.Digest[i] / 127.5) - 1.0) * 0.5;
        return w;
    }

    private static double Dot(double[] a, double[] b)
    {
        double s = 0;
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++) s += a[i] * b[i];
        return s;
    }

    private static double Sigmoid(double x) => 1.0 / (1.0 + Math.Exp(-x));
}
