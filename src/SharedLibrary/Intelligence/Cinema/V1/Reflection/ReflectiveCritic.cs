// Bharat Cinema OS - Phase E. Reflective critic.
// Pure-static. Composes signed motion + attention + motif against
// the signed ENS tensor and a frame-bytes digest to produce a four-
// scalar CritiqueReport. Reason-trace cinema.reflect.critic. Charter
// fixture signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.Reflection;

public static class ReflectiveCritic
{
    public const string Ns = "cinema.reflect.critic";

    // DoD threshold per roadmap: any score < this triggers regen.
    public const double DefaultPassThreshold = 0.5;

    public static CritiqueReport Analyse(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        MotionGrammarReceipt motion,
        CinematicAttentionReceipt attention,
        MotifEngineReceipt motif,
        ReadOnlySpan<byte> frameBytes,
        double passThreshold = DefaultPassThreshold)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(motion);
        ArgumentNullException.ThrowIfNull(attention);
        ArgumentNullException.ThrowIfNull(motif);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))   throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))     throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(motion.MotionHashBlake2b))     throw new InvalidOperationException(Reason("motion-unsigned"));
        if (string.IsNullOrEmpty(attention.AttentionHashBlake2b)) throw new InvalidOperationException(Reason("attention-unsigned"));
        if (string.IsNullOrEmpty(motif.MotifHashBlake2b))       throw new InvalidOperationException(Reason("motif-unsigned"));
        if (frameBytes.Length == 0) throw new InvalidOperationException(Reason("frames-empty"));

        // Frame digest binds the report to a concrete pixel sample so a
        // tampered frame breaks verify (Phase E gate test).
        var frameHash = Blake2bHash.Hash(frameBytes.ToArray(), 32);

        // Emotional continuity: motion rhythm + breath rhythm both
        // measure intra-shot stability; the more rhythm we have, the
        // more continuous the cut feels.
        double continuity = Clamp01(motion.RhythmContinuity * 0.6 + motion.BreathRhythm * 0.4);

        // Pacing fatigue: high attention pacing tempo with low dwell
        // ratio is what burns a viewer. Score is "non-fatigue", so we
        // invert it.
        double fatigueRaw = Clamp01(attention.PacingTempo * 0.6 + (1.0 - attention.DwellRatio) * 0.4);
        double nonFatigue = Clamp01(1.0 - fatigueRaw);

        // Symbolic coherence: how well the tensor's dominant emotion
        // aligns with the motif scale.
        double coherence = SymbolicCoherence(tensor, motif);

        // Attention drift prediction: loose framing + fast pacing
        // both push the eye off-target. Intentional vertical intent
        // (a divinity-up tilt, a grief-down hang) is composed
        // cinematography, NOT drift, so it is deliberately excluded
        // from this score. Score is "anti-drift".
        double drift = Clamp01(attention.PacingTempo * 0.5 + (1.0 - attention.FramingTightness) * 0.5);
        double antiDrift = Clamp01(1.0 - drift);

        bool verdict = continuity   >= passThreshold
                    && nonFatigue   >= passThreshold
                    && coherence    >= passThreshold
                    && antiDrift    >= passThreshold;

        return new CritiqueReport(
            Schema: CritiqueReport.SchemaTag,
            JobId: request.JobId,
            EmotionalContinuity: continuity,
            PacingFatigue: nonFatigue,
            SymbolicCoherence: coherence,
            AttentionDrift: antiDrift,
            Verdict: verdict,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourceMotifHashBlake2b: motif.MotifHashBlake2b,
            SourceAttentionHashBlake2b: attention.AttentionHashBlake2b,
            SourceMotionHashBlake2b: motion.MotionHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            FrameDigestHashBlake2b: Convert.ToHexString(frameHash.Digest),
            CritiqueHashBlake2b: "",
            SignatureHex: "");
    }

    private static double SymbolicCoherence(EnsEmotionalTensor t, MotifEngineReceipt motif)
    {
        // Each scale "wants" a dominant axis. Coherence = the dominant
        // axis value when motif's scale matches; 0.5 otherwise.
        return motif.ScaleName switch
        {
            "ionian"   => t.Divinity,
            "aeolian"  => t.Grief,
            "phrygian" => t.Fear,
            "locrian"  => t.WarPressure,
            "dorian"   => 0.5,  // neutral default
            _          => 0.0,
        };
    }

    private static byte[] CanonicalJson(CritiqueReport r)
    {
        var stripped = r with { CritiqueHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static CritiqueReport Sign(CritiqueReport r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            CritiqueHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CritiqueReport r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.CritiqueHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.CritiqueHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
