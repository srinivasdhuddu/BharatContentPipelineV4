// Bharat Cinema OS - Epic CTVE-2 - MotionLivenessGuard.
// Cinematic Truth Verification Engine, axis #2: "do these
// frames actually MOVE, or is it a slideshow?". Deterministic
// block-matching, no ML.
//
// Algorithm:
//   pair_energy(a, b) = (bytes that differ between a and b)
//                       / max(len(a), len(b))   in [0, 1]
//   guard.Inspect:
//     - all frames must be same length (this guard requires a
//       uniform raster size; the receipt records it)
//     - for each consecutive pair (frames N-1 pairs):
//         compute pair_energy; flag repeated pairs (energy=0)
//     - REJECT if any pair has energy=0  (CTVE DoD #6: a
//       repeated-frame sequence MUST trip MotionLiveness)
//     - REJECT if mean pair energy < liveness floor
//     - otherwise PASS
//
// Ns cinema.ctve.motion.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ctve.V1;

public static class MotionLivenessGuard
{
    public const string Ns = "cinema.ctve.motion";

    public static MotionLivenessReceipt Inspect(
        string beatId,
        IReadOnlyList<byte[]> frameBytes,
        double livenessFloor = MotionLivenessReceipt.DefaultLivenessFloor)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        ArgumentNullException.ThrowIfNull(frameBytes);
        if (frameBytes.Count < 2) throw new InvalidOperationException(Reason("frames-insufficient|need>=2|got=" + frameBytes.Count.ToString(CultureInfo.InvariantCulture)));
        if (livenessFloor < 0.0 || livenessFloor > 1.0)
            throw new InvalidOperationException(Reason("floor-out-of-range|floor=" + livenessFloor.ToString("F6", CultureInfo.InvariantCulture)));

        int expectedLen = frameBytes[0]?.Length ?? 0;
        if (expectedLen == 0) throw new InvalidOperationException(Reason("frame-bytes-empty|index=0"));
        for (int i = 1; i < frameBytes.Count; i++)
        {
            var f = frameBytes[i];
            if (f is null || f.Length == 0)
                throw new InvalidOperationException(Reason("frame-bytes-empty|index=" + i.ToString(CultureInfo.InvariantCulture)));
            if (f.Length != expectedLen)
                throw new InvalidOperationException(
                    Reason($"frame-length-mismatch|index={i}|expected={expectedLen}|got={f.Length}"));
        }

        // Merkle (same algorithm as I2 EeveeNextRunner / CTVE-1).
        var sbMer = new StringBuilder();
        for (int i = 0; i < frameBytes.Count; i++)
        {
            if (i > 0) sbMer.Append('|');
            sbMer.Append(Convert.ToHexString(Blake2bHash.Hash(frameBytes[i], 32).Digest));
        }
        string merkleHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(sbMer.ToString()), 32).Digest);

        int pairCount = frameBytes.Count - 1;
        double minE = double.PositiveInfinity;
        double sumE = 0.0;
        int minIdx = -1;
        int repeated = 0;
        for (int i = 0; i < pairCount; i++)
        {
            double e = PairEnergy(frameBytes[i], frameBytes[i + 1]);
            sumE += e;
            if (e < minE) { minE = e; minIdx = i; }
            if (e == 0.0) repeated++;
        }
        double meanE = sumE / pairCount;

        bool pass;
        string reason;
        if (repeated > 0)
        {
            pass = false;
            reason = Reason($"reject|repeated-pair|pair-index={minIdx}|count={repeated}|floor={livenessFloor.ToString("F6", CultureInfo.InvariantCulture)}");
        }
        else if (meanE < livenessFloor)
        {
            pass = false;
            reason = Reason($"reject|mean-below-floor|mean={meanE.ToString("F6", CultureInfo.InvariantCulture)}|floor={livenessFloor.ToString("F6", CultureInfo.InvariantCulture)}");
        }
        else
        {
            pass = true;
            reason = Reason($"pass|mean={meanE.ToString("F6", CultureInfo.InvariantCulture)}|min={minE.ToString("F6", CultureInfo.InvariantCulture)}|floor={livenessFloor.ToString("F6", CultureInfo.InvariantCulture)}");
        }

        return new MotionLivenessReceipt(
            Schema: MotionLivenessReceipt.SchemaTag,
            BeatId: beatId,
            FrameCount: frameBytes.Count,
            PairCount: pairCount,
            LivenessFloor: livenessFloor,
            MinPairEnergy: minE,
            MeanPairEnergy: meanE,
            MinPairIndex: minIdx,
            RepeatedPairCount: repeated,
            Pass: pass,
            Reason: reason,
            FrameBytesMerkleHashBlake2b: merkleHex,
            GuardHashBlake2b: "",
            SignatureHex: "");
    }

    public static double PairEnergy(byte[] a, byte[] b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        int len = Math.Max(a.Length, b.Length);
        if (len == 0) return 0.0;
        int diff = 0;
        int common = Math.Min(a.Length, b.Length);
        for (int i = 0; i < common; i++) if (a[i] != b[i]) diff++;
        diff += Math.Abs(a.Length - b.Length);
        return diff / (double)len;
    }

    public static MotionLivenessReceipt Sign(MotionLivenessReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            GuardHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MotionLivenessReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.GuardHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.GuardHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalJson(MotionLivenessReceipt r)
    {
        var stripped = r with { GuardHashBlake2b = "", SignatureHex = "" };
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

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
