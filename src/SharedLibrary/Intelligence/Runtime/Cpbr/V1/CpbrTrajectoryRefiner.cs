// Bharat Cinema OS · Stream 12 — Cinematic Physics Beyond Realism (CPBR).
// Pure-static, deterministic, RSA-signed trajectory refinement primitive.
//
// Per AIM §11 Stream 12 / TASK_STREAM_12_LONG_HORIZON.md, CPBR is the
// long-horizon refinement of a narrative-trajectory cell given:
//   (signed EnsEmotionalTensor, NativityLane, prior trajectory hash).
//
// Output: signed CpbrTrajectoryRefinement carrying:
//   - BeyondRealismIntensity ∈ [0,1]   how far this beat pushes physics from naturalism
//   - NarrativeConfidence    ∈ [0,1]   confidence in the refined trajectory
//   - RefinedTrajectoryHash  64-hex     deterministic Blake2b of inputs
//
// Distinct from cinema.acpbr.* (cinematic-engine math).
// Distinct from cinema.erse.* (multiverse exploration / proposal-only).
// Ns: runtime.cpbr.v1.refinement (spec-exact "runtime.cpbr.v1").

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Cpbr.V1;

public sealed record CpbrTrajectoryRefinement(
    string Schema,
    string BeatId,
    string LaneTag,
    string PriorTrajectoryHashBlake2b,
    double BeyondRealismIntensity,
    double NarrativeConfidence,
    string RefinedTrajectoryHashBlake2b,
    string SourceTensorHashBlake2b,
    string DeltaHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "runtime.cpbr.v1.refinement.v1";
}

public static class CpbrTrajectoryRefiner
{
    public const string Ns = "runtime.cpbr.v1.refinement";
    public const string ZeroPriorHash = "0000000000000000000000000000000000000000000000000000000000000000";

    public static CpbrTrajectoryRefinement Derive(
        EnsEmotionalTensor tensor,
        NativityLane lane,
        string priorTrajectoryHashBlake2b,
        BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned-hash"));
        if (string.IsNullOrEmpty(tensor.SignatureHex))
            throw new InvalidOperationException(Reason("tensor-unsigned-sig"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrEmpty(priorTrajectoryHashBlake2b))
            throw new InvalidOperationException(Reason("prior-hash-empty"));
        if (priorTrajectoryHashBlake2b.Length != 64)
            throw new InvalidOperationException(Reason("prior-hash-length"));

        // Closed-form CPBR formulas:
        //   intensity = clamp01(0.50·divinity + 0.40·awe + 0.30·warPressure + 0.20·grief - 0.30·intimacy)
        //   confidence = clamp01(0.5 + 0.40·hope + 0.30·intimacy + 0.30·divinity - 0.40·fear - 0.30·tension)
        double intensity = Clamp01(
            0.50 * tensor.Divinity +
            0.40 * tensor.Awe +
            0.30 * tensor.WarPressure +
            0.20 * tensor.Grief -
            0.30 * tensor.Intimacy);
        double confidence = Clamp01(
            0.50 +
            0.40 * tensor.Hope +
            0.30 * tensor.Intimacy +
            0.30 * tensor.Divinity -
            0.40 * tensor.Fear -
            0.30 * tensor.Tension);

        string laneTag = lane.Tag();
        string refinedHash = ComputeRefinedTrajectoryHash(
            tensor.TensorHashBlake2b, laneTag, priorTrajectoryHashBlake2b, intensity, confidence);

        var draft = new CpbrTrajectoryRefinement(
            Schema: CpbrTrajectoryRefinement.SchemaTag,
            BeatId: tensor.BeatId,
            LaneTag: laneTag,
            PriorTrajectoryHashBlake2b: priorTrajectoryHashBlake2b,
            BeyondRealismIntensity: intensity,
            NarrativeConfidence: confidence,
            RefinedTrajectoryHashBlake2b: refinedHash,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            DeltaHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(CpbrTrajectoryRefinement r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != CpbrTrajectoryRefinement.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.DeltaHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (!InUnit(r.BeyondRealismIntensity)) return false;
        if (!InUnit(r.NarrativeConfidence)) return false;
        if (string.IsNullOrEmpty(r.RefinedTrajectoryHashBlake2b) || r.RefinedTrajectoryHashBlake2b.Length != 64) return false;
        if (string.IsNullOrEmpty(r.PriorTrajectoryHashBlake2b) || r.PriorTrajectoryHashBlake2b.Length != 64) return false;
        if (!NativityLaneExtensions.TryParse(r.LaneTag, out _)) return false;

        // Re-derive trajectory hash → tampering breaks verify.
        string expectedHash = ComputeRefinedTrajectoryHash(
            r.SourceTensorHashBlake2b, r.LaneTag, r.PriorTrajectoryHashBlake2b,
            r.BeyondRealismIntensity, r.NarrativeConfidence);
        if (!string.Equals(expectedHash, r.RefinedTrajectoryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.DeltaHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static string ComputeRefinedTrajectoryHash(
        string tensorHash, string laneTag, string priorHash, double intensity, double confidence)
    {
        var sb = new StringBuilder();
        sb.Append(Ns).Append('|');
        sb.Append(tensorHash).Append('|');
        sb.Append(laneTag).Append('|');
        sb.Append(priorHash).Append('|');
        sb.Append(intensity.ToString("F17", CultureInfo.InvariantCulture)).Append('|');
        sb.Append(confidence.ToString("F17", CultureInfo.InvariantCulture));
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static CpbrTrajectoryRefinement Sign(CpbrTrajectoryRefinement r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            DeltaHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(CpbrTrajectoryRefinement r)
    {
        var stripped = r with { DeltaHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteString("lane", stripped.LaneTag);
            w.WriteString("priorHash", stripped.PriorTrajectoryHashBlake2b);
            w.WriteString("intensity", stripped.BeyondRealismIntensity.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("confidence", stripped.NarrativeConfidence.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("refinedHash", stripped.RefinedTrajectoryHashBlake2b);
            w.WriteString("tensorHash", stripped.SourceTensorHashBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;
    private static bool InUnit(double v) => double.IsFinite(v) && v >= 0.0 && v <= 1.0;
    public static string Reason(string detail) => $"{Ns}/{detail}";
}
