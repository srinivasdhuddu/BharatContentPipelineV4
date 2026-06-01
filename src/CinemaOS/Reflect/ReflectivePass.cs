// Bharat Master P0k — Pillar Reflect · ReflectivePass pure-static.
//
// Brother's layer 11 made real: the system watches its own output,
// simulates an Audience Subconscious Twin, scores along four
// ReflectAxis values, and emits a signed ReflectiveVerdict carrying
// a counterfactual on every score (CIL #3) plus the CIL #2 cache
// key and CIL #5 cognitive-bundle hash.
//
// Pure-static + stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.reflect.pass" echoed in every reason (charter #5).
// Determinism contract (charter #4): same input → byte-equal
// canonical JSON → identical Blake2b → identical RSA signature.
//
// Five CIL constraints (per memory: "Five hard CIL constraints"):
//   #1 Behind determinism — this Pass is PROPOSAL-ONLY and SCORED.
//      It never mutates the field, tensor, beat, or music. Callers
//      may use the verdict to choose to regenerate; the primitive
//      math is untouched.
//   #2 Seed-replayable inference cache — CacheKeyHex below is
//      Blake2b(utf8(seed) || utf8(weightsHash) || Blake2b(canonical(input))).
//      The Pass itself is a pure function; callers may key any
//      backing cache by this string.
//   #3 Counterfactual on every output — every ReflectScore carries
//      a Counterfactual ∈ [0,1] (or NaN if frozen) describing the
//      score under the ideal alternate world for that axis.
//   #4 Privacy budget — if PrivacyBudgetEpsilon ≤ 0 or NaN, every
//      score is NaN with a "frozen" reason and OverallResonance is
//      NaN. The twin projection still runs (no PII) but the verdict
//      flags PrivacyFrozen = true.
//   #5 Provenance — CognitiveBundleHashHex below is Blake2b over the
//      canonical (Scores ⊕ Twin ⊕ Overall ⊕ Frozen) payload and is
//      the value the downstream ProvenanceClaim.CognitiveBundleHash
//      must embed.
//
// HONEST SCOPE (charter rule #12): the per-axis scoring is a
// defensible algebraic surface, not a learned model. The "model
// version" string is brought in by the caller for the cache key
// only; this Pass does not call any model. EEG / eye-tracking /
// dwell-regression-trained audience response models belong to a
// later epic.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using CinemaOS.Ccg;
using CinemaOS.Field;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Reflect;

/// <summary>
/// Pillar Reflect · pure-static Reflective Pass.
/// </summary>
public static class ReflectivePass
{
    private const string Ns = "cinema.reflect.pass";

    /// <summary>
    /// Run the Reflective Pass on one tick. Pure; returns a new
    /// <see cref="ReflectiveVerdict"/>.
    /// </summary>
    public static ReflectiveVerdict Evaluate(ReflectInput input)
    {
        var twin = AudienceTwin.Project(input.CurrentField);
        var frozen =
            !(input.PrivacyBudgetEpsilon > 0.0) ||
            double.IsNaN(input.PrivacyBudgetEpsilon);

        var cacheKey = ComputeCacheKey(input);

        if (frozen)
        {
            var frozenScores = ImmutableArray.CreateBuilder<ReflectScore>(4);
            for (var a = 0; a < 4; a++)
            {
                var axis = (ReflectAxis)a;
                frozenScores.Add(new ReflectScore(
                    Axis: axis,
                    Score: double.NaN,
                    Counterfactual: double.NaN,
                    Reason:
                        $"{Ns}.{axis.ToString().ToLowerInvariant()}.frozen." +
                        $"eps={input.PrivacyBudgetEpsilon}"));
            }
            var frozenScoresImm = frozenScores.ToImmutable();
            var frozenBundle = ComputeBundleHash(
                frozenScoresImm, twin, double.NaN, true);

            return new ReflectiveVerdict(
                TimestampUtc: input.TimestampUtc,
                Scores: frozenScoresImm,
                AudienceTwin: twin,
                OverallResonance: double.NaN,
                PrivacyFrozen: true,
                CacheKeyHex: cacheKey,
                CognitiveBundleHashHex: frozenBundle,
                Reason:
                    $"{Ns}.evaluate.frozen.eps={input.PrivacyBudgetEpsilon}." +
                    $"twin.res={twin.PredictedResonance:F4}");
        }

        var continuity = ContinuityScore(
            input.PreviousField, input.CurrentField);
        var coherence = CoherenceScore(
            input.PreviousSymbolTokens, input.CurrentSymbolTokens);
        var pacing = PacingScore(
            input.PreviousTensor, input.CurrentTensor);
        var payoff = TensionPayoffScore(
            input.PreviousBeatKind, input.CurrentBeatKind);

        var scores = ImmutableArray.Create(
            new ReflectScore(
                Axis: ReflectAxis.EmotionalContinuity,
                Score: continuity,
                Counterfactual: 1.0,
                Reason:
                    $"{Ns}.emotionalcontinuity.score={continuity:F4}." +
                    $"cf=1.0000.delta={1.0 - continuity:F4}"),
            new ReflectScore(
                Axis: ReflectAxis.SymbolicCoherence,
                Score: coherence,
                Counterfactual: 1.0,
                Reason:
                    $"{Ns}.symboliccoherence.score={coherence:F4}." +
                    $"cf=1.0000.delta={1.0 - coherence:F4}"),
            new ReflectScore(
                Axis: ReflectAxis.PacingFlow,
                Score: pacing,
                Counterfactual: 1.0,
                Reason:
                    $"{Ns}.pacingflow.score={pacing:F4}." +
                    $"cf=1.0000.delta={1.0 - pacing:F4}"),
            new ReflectScore(
                Axis: ReflectAxis.TensionPayoff,
                Score: payoff,
                Counterfactual: 1.0,
                Reason:
                    $"{Ns}.tensionpayoff.score={payoff:F4}." +
                    $"prev={Normalise(input.PreviousBeatKind)}." +
                    $"curr={Normalise(input.CurrentBeatKind)}.cf=1.0000"));

        var meanScore = (continuity + coherence + pacing + payoff) / 4.0;
        var overall = Clamp01(0.5 * meanScore + 0.5 * twin.PredictedResonance);

        var bundle = ComputeBundleHash(scores, twin, overall, false);

        return new ReflectiveVerdict(
            TimestampUtc: input.TimestampUtc,
            Scores: scores,
            AudienceTwin: twin,
            OverallResonance: overall,
            PrivacyFrozen: false,
            CacheKeyHex: cacheKey,
            CognitiveBundleHashHex: bundle,
            Reason:
                $"{Ns}.evaluate.cont={continuity:F4}.coh={coherence:F4}." +
                $"pace={pacing:F4}.payoff={payoff:F4}.overall={overall:F4}." +
                $"twin.res={twin.PredictedResonance:F4}");
    }

    /// <summary>
    /// Tick-over-tick continuity ∈ [0,1] = 1 − mean(|Δchannel|) over
    /// matched cells. Mismatched cell counts collapse to the shorter
    /// length; empty fields return 1.0 (no discontinuity to report).
    /// </summary>
    public static double ContinuityScore(
        EmotionalField prev, EmotionalField curr)
    {
        var n = Math.Min(prev.Cells.Length, curr.Cells.Length);
        if (n == 0) return 1.0;
        var total = 0.0;
        var count = 0;
        for (var i = 0; i < n; i++)
        {
            var p = prev.Cells[i].Channels;
            var c = curr.Cells[i].Channels;
            var m = Math.Min(p.Length, c.Length);
            for (var a = 0; a < m; a++)
            {
                total += Math.Abs(p[a] - c[a]);
                count++;
            }
        }
        if (count == 0) return 1.0;
        return Clamp01(1.0 - (total / count));
    }

    /// <summary>
    /// Symbol-token coherence ∈ [0,1] = Jaccard similarity of the
    /// prev vs current token sets. Both empty → 1.0 (no contradiction).
    /// </summary>
    public static double CoherenceScore(
        ImmutableArray<string> prev, ImmutableArray<string> curr)
    {
        var p = prev.IsDefault ? ImmutableArray<string>.Empty : prev;
        var c = curr.IsDefault ? ImmutableArray<string>.Empty : curr;
        if (p.Length == 0 && c.Length == 0) return 1.0;

        var setP = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < p.Length; i++) setP.Add(p[i]);
        var setC = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < c.Length; i++) setC.Add(c[i]);

        var inter = 0;
        foreach (var t in setP) if (setC.Contains(t)) inter++;
        var union = setP.Count + setC.Count - inter;
        if (union == 0) return 1.0;
        return Clamp01((double)inter / union);
    }

    /// <summary>
    /// Pacing-flow score ∈ [0,1] = 1 − |Γmean_now − Γmean_prev|.
    /// A smooth Γ-mean trajectory = high score; a lurch = low score.
    /// </summary>
    public static double PacingScore(
        CinematicGravityTensor prev, CinematicGravityTensor curr)
    {
        var p = GammaMean(prev);
        var c = GammaMean(curr);
        return Clamp01(1.0 - Math.Abs(p - c));
    }

    /// <summary>
    /// Beat-progression payoff ∈ [0,1]. Defensible 9-edge table over
    /// the four beat kinds emitted by P0i (confrontation, tension,
    /// drift, stillness). Unknown / empty edges → 0.5 (neutral).
    /// </summary>
    public static double TensionPayoffScore(string prevKind, string currKind)
    {
        var p = Normalise(prevKind);
        var c = Normalise(currKind);
        if (p.Length == 0 || c.Length == 0) return 0.5;

        // Resolutions — high payoff.
        if (p == "confrontation" && c == "stillness") return 1.0;
        if (p == "tension"       && c == "confrontation") return 0.9;
        if (p == "drift"         && c == "tension") return 0.8;
        if (p == "stillness"     && c == "drift") return 0.7;

        // Eased landings.
        if (p == "drift"         && c == "stillness") return 0.6;
        if (p == "stillness"     && c == "tension") return 0.6;

        // Plateaus — stable but flat.
        if (p == c) return 0.5;

        // Re-escalations — pay the audience back later, not yet.
        if (p == "confrontation" && c == "tension") return 0.3;
        if (p == "tension"       && c == "drift") return 0.4;

        return 0.5;
    }

    /// <summary>
    /// CIL #2 cache key hex = Blake2b(seed || weightsHash || Blake2b(canonical(input))).
    /// </summary>
    public static string ComputeCacheKey(ReflectInput input)
    {
        var inputHash = Blake2bHash.Hash(CanonicalJson(input), 32).Digest;
        using var ms = new MemoryStream();
        var seedBytes = Encoding.UTF8.GetBytes(input.Seed ?? string.Empty);
        var weightsBytes = Encoding.UTF8.GetBytes(
            input.ModelVersionWeightsHash ?? string.Empty);
        ms.Write(seedBytes, 0, seedBytes.Length);
        ms.Write(weightsBytes, 0, weightsBytes.Length);
        ms.Write(inputHash, 0, inputHash.Length);
        var outer = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(outer.Digest);
    }

    /// <summary>
    /// CIL #5 bundle-hash hex over the verdict payload (scores + twin
    /// + overall + frozen). This is the value to embed into the
    /// downstream <c>ProvenanceClaim.CognitiveBundleHash</c>.
    /// </summary>
    public static string ComputeBundleHash(
        ImmutableArray<ReflectScore> scores,
        AudienceTwinProjection twin,
        double overall,
        bool frozen)
    {
        var payload = new
        {
            scores = scores,
            twin = twin,
            overall = double.IsNaN(overall) ? "NaN" : overall.ToString(
                "G17", CultureInfo.InvariantCulture),
            frozen = frozen,
        };
        var opts = CanonicalOptions();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, opts);
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    /// <summary>Canonical JSON of a <see cref="ReflectInput"/>.</summary>
    public static byte[] CanonicalJson(ReflectInput input)
    {
        return JsonSerializer.SerializeToUtf8Bytes(input, CanonicalOptions());
    }

    /// <summary>Canonical JSON of a <see cref="ReflectiveVerdict"/>.</summary>
    public static byte[] CanonicalJson(ReflectiveVerdict verdict)
    {
        return JsonSerializer.SerializeToUtf8Bytes(verdict, CanonicalOptions());
    }

    /// <summary>Blake2b-256 hex of the verdict's canonical JSON.</summary>
    public static string Blake2bHex(ReflectiveVerdict verdict)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(verdict), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>Textbook-RSA sign — fixture triple round-trips.</summary>
    public static string SignHex(
        ReflectiveVerdict verdict, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(verdict), 32);
        var msg = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a previously generated verdict signature.</summary>
    public static bool VerifyHex(
        ReflectiveVerdict verdict, string signatureHex,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(verdict), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber,
            CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static double GammaMean(CinematicGravityTensor t)
    {
        var n = t.Cells.Length;
        if (n == 0) return 0.0;
        var s = 0.0;
        for (var i = 0; i < n; i++) s += t.Cells[i].Gamma;
        return Clamp01(s / n);
    }

    private static string Normalise(string? s) =>
        (s ?? string.Empty).Trim().ToLowerInvariant();

    private static JsonSerializerOptions CanonicalOptions() =>
        new()
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling =
                System.Text.Json.Serialization.JsonNumberHandling
                    .AllowNamedFloatingPointLiterals,
        };

    private static double Clamp01(double v) =>
        v < 0 ? 0 : (v > 1 ? 1 : v);
}
