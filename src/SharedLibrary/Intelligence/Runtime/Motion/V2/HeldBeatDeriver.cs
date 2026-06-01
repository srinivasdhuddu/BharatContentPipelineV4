// Bharat Cinema OS · Tier 6.1 / Stream 03 — HeldBeat motion-grammar primitive.
// Closes spec gap: Hesitation / MicroTremor / BreathRhythm already shipped
// in cinema.motion.grammar (`MotionGrammarReceipt`); HELDBEAT was missing.
// Per TASK_STREAM_03_PERFORMANCE acceptance #4 the 4 primitives Hesitation,
// Tremor, Breath, HeldBeat must derive from EmotionTensor axes.
//
// HeldBeat = sacred-suspension duration in seconds when the performer/
// camera holds on a single emotional crest. Triggered by high awe+divinity
// against low chaos. Pure-static, deterministic, RSA-signed. Spec-exact
// Ns "runtime.motion.v2.held-beat".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Motion.V2;

public sealed record HeldBeatPrimitive(
    string Schema,
    string BeatId,
    double DurationSeconds,        // [0, 6]
    double SacredSuspensionScore,  // [0, 1]
    bool IsHeldBeat,               // true iff DurationSeconds >= 1.0
    string SourceTensorHashBlake2b,
    IReadOnlyList<string> ReasonTrace,
    string PrimitiveHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "runtime.motion.v2.held-beat.v1";
    public const double MaxDurationSeconds = 6.0;
    public const double HoldThresholdSeconds = 1.0;
}

public static class HeldBeatDeriver
{
    public const string Ns = "runtime.motion.v2.held-beat";

    public static HeldBeatPrimitive Derive(
        EnsEmotionalTensor tensor,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(tensor.SignatureHex))
            throw new InvalidOperationException(Reason("tensor-unsigned-sig"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));

        // SacredSuspensionScore: awe+divinity drive UP, war+fear drive DOWN,
        // grief contributes (still-grief is also a hold), tension breaks the hold.
        double up    = 0.55 * tensor.Awe + 0.45 * tensor.Divinity + 0.25 * tensor.Grief + 0.15 * tensor.Intimacy;
        double down  = 0.50 * tensor.WarPressure + 0.40 * tensor.Tension + 0.30 * tensor.Fear;
        double score = Clamp01(up - down + 0.1);

        // Duration is monotonic in score, clamped to MaxDurationSeconds.
        // score=0.0 → 0s; score=1.0 → MaxDurationSeconds.
        double duration = score * HeldBeatPrimitive.MaxDurationSeconds;
        bool isHeld = duration >= HeldBeatPrimitive.HoldThresholdSeconds;

        var reasons = new List<string>
        {
            $"{Ns}/beat={tensor.BeatId}",
            $"{Ns}/up={up.ToString("F4", CultureInfo.InvariantCulture)}|down={down.ToString("F4", CultureInfo.InvariantCulture)}",
            $"{Ns}/score={score.ToString("F4", CultureInfo.InvariantCulture)}|duration={duration.ToString("F4", CultureInfo.InvariantCulture)}s",
            $"{Ns}/isHeldBeat={(isHeld ? "true" : "false")}|threshold={HeldBeatPrimitive.HoldThresholdSeconds.ToString("F4", CultureInfo.InvariantCulture)}s",
        };

        var p = new HeldBeatPrimitive(
            Schema: HeldBeatPrimitive.SchemaTag,
            BeatId: tensor.BeatId,
            DurationSeconds: duration,
            SacredSuspensionScore: score,
            IsHeldBeat: isHeld,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            ReasonTrace: reasons,
            PrimitiveHashBlake2b: "",
            SignatureHex: "");

        return Sign(p, d, n);
    }

    public static bool Verify(HeldBeatPrimitive p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != HeldBeatPrimitive.SchemaTag) return false;
        if (string.IsNullOrEmpty(p.PrimitiveHashBlake2b) || string.IsNullOrEmpty(p.SignatureHex)) return false;
        if (p.ReasonTrace is null || p.ReasonTrace.Count < 3) return false;
        if (!double.IsFinite(p.DurationSeconds) || p.DurationSeconds < 0.0 || p.DurationSeconds > HeldBeatPrimitive.MaxDurationSeconds) return false;
        if (!double.IsFinite(p.SacredSuspensionScore) || p.SacredSuspensionScore < 0.0 || p.SacredSuspensionScore > 1.0) return false;
        // IsHeldBeat must match DurationSeconds threshold
        bool expectedHeld = p.DurationSeconds >= HeldBeatPrimitive.HoldThresholdSeconds;
        if (p.IsHeldBeat != expectedHeld) return false;
        // Duration must match score × MaxDuration within float epsilon
        double expectedDuration = p.SacredSuspensionScore * HeldBeatPrimitive.MaxDurationSeconds;
        if (Math.Abs(p.DurationSeconds - expectedDuration) > 1e-9) return false;

        var bytes = Canonical(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.PrimitiveHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static HeldBeatPrimitive Sign(HeldBeatPrimitive p, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            PrimitiveHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(HeldBeatPrimitive p)
    {
        var stripped = p with { PrimitiveHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteString("duration", stripped.DurationSeconds.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("score", stripped.SacredSuspensionScore.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteBoolean("isHeldBeat", stripped.IsHeldBeat);
            w.WriteString("tensorHash", stripped.SourceTensorHashBlake2b);
            w.WriteStartArray("reasonTrace");
            foreach (var s in stripped.ReasonTrace) w.WriteStringValue(s);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;
    public static string Reason(string detail) => $"{Ns}/{detail}";
}
