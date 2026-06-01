// Bharat Cinema OS · E51 — Cinematic Reflection Cycle (CRC).
// Closed-loop scoring of every emission. Takes (intention-score,
// observed-score, prev-iteration-score) → CinematicReflectionScore
// with deterministic convergence flag (verdict "converged" iff
// |delta-to-intention| ≤ ConvergenceEpsilon, "converging" iff
// trending toward intention, "diverging" otherwise). Iteration ceiling
// MaxIterations=3 per FalsifiableGate G6-E51
// ("crc-reflection-converges-within-3-iterations").

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Crc.V1;

public sealed record CinematicReflectionScore(
    string Schema,
    string EmissionId,
    int IterationOrdinal,           // 1..MaxIterations
    double IntentionScore,          // [0,1] target
    double ObservedScore,           // [0,1] measured
    double PreviousObservedScore,   // [0,1] previous iteration; 0 when IterationOrdinal=1
    double DeltaToIntention,        // signed: observed - intention
    double DeltaToPrevious,         // signed: observed - previousObserved
    string Verdict,                 // "converged" | "converging" | "diverging" | "initial"
    IReadOnlyList<string> ReasonTrace,
    string ScoreHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.crc.reflection.v1";
    public const int MaxIterations = 3;
    public const double ConvergenceEpsilon = 0.05;
    public static readonly IReadOnlyList<string> ValidVerdicts = new[]{"converged","converging","diverging","initial"};
}

public static class CinematicReflectionCycle
{
    public const string Ns = "cinema.crc.reflection";

    public static CinematicReflectionScore Score(
        string emissionId,
        int iterationOrdinal,
        double intentionScore,
        double observedScore,
        double previousObservedScore,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(emissionId))
            throw new InvalidOperationException(Reason("emission-id-empty"));
        if (iterationOrdinal < 1 || iterationOrdinal > CinematicReflectionScore.MaxIterations)
            throw new InvalidOperationException(Reason($"iteration-ordinal-oor:{iterationOrdinal}"));
        AssertUnit(intentionScore, "intention");
        AssertUnit(observedScore, "observed");
        if (iterationOrdinal == 1)
        {
            if (previousObservedScore != 0.0)
                throw new InvalidOperationException(Reason("iteration-1-must-have-zero-prev"));
        }
        else AssertUnit(previousObservedScore, "previous-observed");

        double dIntent = observedScore - intentionScore;
        double dPrev   = observedScore - previousObservedScore;
        double absDelta = Math.Abs(dIntent);
        double absPrev  = Math.Abs(previousObservedScore - intentionScore);

        string verdict;
        if (iterationOrdinal == 1) verdict = "initial";
        else if (absDelta <= CinematicReflectionScore.ConvergenceEpsilon) verdict = "converged";
        else if (absDelta < absPrev) verdict = "converging";
        else verdict = "diverging";

        var reasons = new List<string>(6)
        {
            $"{Ns}/emission={emissionId}",
            $"{Ns}/iteration={iterationOrdinal}",
            $"{Ns}/intention={intentionScore.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/observed={observedScore.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/delta-to-intention={dIntent.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/verdict={verdict}",
        };

        var score = new CinematicReflectionScore(
            Schema: CinematicReflectionScore.SchemaTag,
            EmissionId: emissionId,
            IterationOrdinal: iterationOrdinal,
            IntentionScore: intentionScore,
            ObservedScore: observedScore,
            PreviousObservedScore: previousObservedScore,
            DeltaToIntention: dIntent,
            DeltaToPrevious: dPrev,
            Verdict: verdict,
            ReasonTrace: reasons,
            ScoreHashBlake2b: "",
            SignatureHex: "");

        return Sign(score, d, n);
    }

    public static bool Verify(CinematicReflectionScore s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != CinematicReflectionScore.SchemaTag) return false;
        if (string.IsNullOrEmpty(s.ScoreHashBlake2b) || string.IsNullOrEmpty(s.SignatureHex)) return false;
        if (!CinematicReflectionScore.ValidVerdicts.Contains(s.Verdict)) return false;
        if (s.ReasonTrace is null || s.ReasonTrace.Count < 3) return false;
        if (s.IterationOrdinal < 1 || s.IterationOrdinal > CinematicReflectionScore.MaxIterations) return false;
        if (!InUnit(s.IntentionScore) || !InUnit(s.ObservedScore)) return false;
        if (s.IterationOrdinal != 1 && !InUnit(s.PreviousObservedScore)) return false;
        if (s.IterationOrdinal == 1 && s.PreviousObservedScore != 0.0) return false;

        // Re-derive verdict
        double absDelta = Math.Abs(s.DeltaToIntention);
        double absPrev  = Math.Abs(s.PreviousObservedScore - s.IntentionScore);
        string expectedVerdict;
        if (s.IterationOrdinal == 1) expectedVerdict = "initial";
        else if (absDelta <= CinematicReflectionScore.ConvergenceEpsilon) expectedVerdict = "converged";
        else if (absDelta < absPrev) expectedVerdict = "converging";
        else expectedVerdict = "diverging";
        if (s.Verdict != expectedVerdict) return false;

        // Re-derive deltas
        double expectedDelta = s.ObservedScore - s.IntentionScore;
        double expectedPrevDelta = s.ObservedScore - s.PreviousObservedScore;
        if (Math.Abs(s.DeltaToIntention - expectedDelta) > 1e-12) return false;
        if (Math.Abs(s.DeltaToPrevious - expectedPrevDelta) > 1e-12) return false;

        var bytes = Canonical(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.ScoreHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static CinematicReflectionScore Sign(CinematicReflectionScore s, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return s with
        {
            ScoreHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(CinematicReflectionScore s)
    {
        var stripped = s with { ScoreHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("emissionId", stripped.EmissionId);
            w.WriteNumber("iteration", stripped.IterationOrdinal);
            w.WriteString("intention", stripped.IntentionScore.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("observed", stripped.ObservedScore.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("prevObserved", stripped.PreviousObservedScore.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("deltaIntent", stripped.DeltaToIntention.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("deltaPrev", stripped.DeltaToPrevious.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("verdict", stripped.Verdict);
            w.WriteStartArray("reasonTrace");
            foreach (var r in stripped.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void AssertUnit(double v, string axis)
    {
        if (!double.IsFinite(v) || v < 0.0 || v > 1.0)
            throw new InvalidOperationException(Reason($"{axis}-oor:{v.ToString("F4", CultureInfo.InvariantCulture)}"));
    }
    private static bool InUnit(double v) => double.IsFinite(v) && v >= 0.0 && v <= 1.0;

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
