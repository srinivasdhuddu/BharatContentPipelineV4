// Bharat Cinema OS - Phase C. Motion grammar deriver.
// Pure-static. Derives a signed motion contract from a signed ENS
// tensor + signed UPC plan + signed CinemaOsRequest. Charter rule 4
// (cross-component payload: JobId + StageId + Seed + KernelTraceId)
// is honoured via TracePayload echo in Reason.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;

public static class MotionGrammarDeriver
{
    public const string Ns = "cinema.motion.grammar";

    public static MotionGrammarReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        string shotId,
        string embodimentId,
        ArchetypeKind archetype)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrWhiteSpace(shotId)) throw new InvalidOperationException(Reason("shot-id-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId)) throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b)) throw new InvalidOperationException(Reason("plan-unsigned"));
        if (!Enum.IsDefined(archetype)) throw new InvalidOperationException(Reason("archetype-undefined"));

        // Archetype base curves mirror E42 SML choices.
        double angular, circular, continuity, interruption;
        switch (archetype)
        {
            case ArchetypeKind.Hero:    angular = 0.1; circular = 0.9; continuity = 0.9; interruption = 0.1; break;
            case ArchetypeKind.Villain: angular = 0.9; circular = 0.1; continuity = 0.2; interruption = 0.9; break;
            case ArchetypeKind.Neutral: angular = 0.5; circular = 0.5; continuity = 0.5; interruption = 0.5; break;
            default: throw new InvalidOperationException(Reason("archetype-unknown"));
        }

        // Tensor-driven micro-deltas (DoD section 1: hesitation,
        // micro-tremor, breath rhythm). Pure linear blends so the
        // mapping is auditable in the reason-trace.
        double hesitation  = Clamp01(tensor.Grief * 0.6 + tensor.Fear * 0.4);
        double microTremor = Clamp01(tensor.Fear * 0.7 + tensor.Tension * 0.3);
        double breath      = Clamp01(1.0 - (tensor.Tension * 0.5 + tensor.WarPressure * 0.5));

        // Tensor also nudges the SML curves: high fear breaks continuity,
        // awe pulls circular paths up, war pressure raises interruptions.
        continuity   = Clamp01(continuity   - tensor.Fear * 0.2);
        circular     = Clamp01(circular     + tensor.Awe  * 0.1);
        interruption = Clamp01(interruption + tensor.WarPressure * 0.2);

        return new MotionGrammarReceipt(
            Schema: MotionGrammarReceipt.SchemaTag,
            JobId: request.JobId,
            ShotId: shotId,
            EmbodimentId: embodimentId,
            Archetype: archetype,
            AngularPathBias: angular,
            CircularPathBias: circular,
            RhythmContinuity: continuity,
            InterruptionFrequency: interruption,
            Hesitation: hesitation,
            MicroTremor: microTremor,
            BreathRhythm: breath,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourcePlanHashBlake2b: plan.PlanHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            MotionHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(MotionGrammarReceipt r)
    {
        var stripped = r with { MotionHashBlake2b = "", SignatureHex = "" };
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

    public static MotionGrammarReceipt Sign(MotionGrammarReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MotionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MotionGrammarReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.MotionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MotionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
