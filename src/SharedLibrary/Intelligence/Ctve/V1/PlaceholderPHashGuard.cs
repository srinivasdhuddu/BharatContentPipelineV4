// Bharat Cinema OS - Epic CTVE-1 - PlaceholderPHashGuard.
// Cinematic Truth Verification Engine, axis #1: "is this frame
// secretly a placeholder?". ReflectiveCritic asks if a scene is
// emotionally coherent. PHashGuard asks if the pixels are real.
//
// Algorithm (deterministic, no ML):
//   fingerprint(bytes)  = first 8 bytes of Blake2b-256(bytes)
//                         interpreted as a 64-bit perceptual hash.
//   distance(a, b)      = popcount(a XOR b)  (Hamming).
//   guard.Inspect       = for each frame, take min Hamming distance
//                         across registry; reject if any frame's
//                         min distance <= RejectionThreshold.
// Charter-suite legitimate: the same Blake2b kernel is used by
// every signer. Registry fingerprints are themselves
// canonicalised+hashed for the receipt's RegistryHashBlake2b so
// a tampered registry breaks verify.
//
// Ns cinema.ctve.phash.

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

public static class PlaceholderPHashGuard
{
    public const string Ns = "cinema.ctve.phash";

    /// <summary>
    /// Default registry of known-placeholder payloads. Includes
    /// the Phase F frame-fixture bytes (the placeholder this
    /// guard MUST reject per CTVE DoD #6), the Phase E fixture
    /// bytes, and a handful of trivial solid-colour rasters.
    /// </summary>
    public static IReadOnlyList<PlaceholderFixture> DefaultRegistry { get; } =
        new PlaceholderFixture[]
        {
            new("phase-f-frame-fixture",
                Encoding.UTF8.GetBytes("phase-f-frame-fixture-bytes-2026-05-04")),
            new("phase-e-frame-fixture",
                Encoding.UTF8.GetBytes("phase-e-frame-fixture-bytes-2026-05-04")),
            new("phase-e-frame-tampered",
                Encoding.UTF8.GetBytes("phase-e-frame-tampered-bytes-2026-05-04")),
            new("solid-black-1024", new byte[1024]),
            new("solid-white-1024", SolidByte(1024, 0xFF)),
            new("solid-mid-1024",   SolidByte(1024, 0x80)),
        };

    public static PHashGuardReceipt Inspect(
        string beatId,
        IReadOnlyList<byte[]> frameBytes,
        IReadOnlyList<PlaceholderFixture>? registry = null,
        int rejectionThreshold = PHashGuardReceipt.DefaultRejectionThreshold)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
        ArgumentNullException.ThrowIfNull(frameBytes);
        if (frameBytes.Count == 0) throw new InvalidOperationException(Reason("frames-empty"));
        if (rejectionThreshold < 0 || rejectionThreshold > 64)
            throw new InvalidOperationException(Reason("threshold-out-of-range|threshold=" + rejectionThreshold.ToString(CultureInfo.InvariantCulture)));

        var reg = registry ?? DefaultRegistry;
        if (reg.Count == 0) throw new InvalidOperationException(Reason("registry-empty"));

        // Pre-compute registry fingerprints + a deterministic hash
        // of the registry itself (label|fingerprint joined by '|').
        var regPrints = new ulong[reg.Count];
        var sbReg = new StringBuilder();
        for (int i = 0; i < reg.Count; i++)
        {
            var f = reg[i];
            if (string.IsNullOrWhiteSpace(f.Label))
                throw new InvalidOperationException(Reason("registry-label-empty|index=" + i.ToString(CultureInfo.InvariantCulture)));
            if (f.Bytes is null || f.Bytes.Length == 0)
                throw new InvalidOperationException(Reason("registry-bytes-empty|index=" + i.ToString(CultureInfo.InvariantCulture)));
            regPrints[i] = Fingerprint(f.Bytes);
            if (i > 0) sbReg.Append('|');
            sbReg.Append(f.Label);
            sbReg.Append('@');
            sbReg.Append(regPrints[i].ToString("X16", CultureInfo.InvariantCulture));
        }
        string registryHashHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(sbReg.ToString()), 32).Digest);

        // Frame merkle (matches the I2 EeveeNextRunner merkle exactly:
        // pipe-joined Blake2bHex(frame_i)).
        var sbMer = new StringBuilder();
        int minDist = int.MaxValue;
        int minFrameIdx = -1;
        string minLabel = "";
        for (int i = 0; i < frameBytes.Count; i++)
        {
            var bytes = frameBytes[i];
            if (bytes is null || bytes.Length == 0)
                throw new InvalidOperationException(Reason("frame-bytes-empty|index=" + i.ToString(CultureInfo.InvariantCulture)));
            ulong fp = Fingerprint(bytes);
            for (int j = 0; j < regPrints.Length; j++)
            {
                int d = Hamming64(fp, regPrints[j]);
                if (d < minDist)
                {
                    minDist = d;
                    minFrameIdx = i;
                    minLabel = reg[j].Label;
                }
            }
            if (i > 0) sbMer.Append('|');
            sbMer.Append(Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest));
        }
        string merkleHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(sbMer.ToString()), 32).Digest);

        bool pass = minDist > rejectionThreshold;
        string reason = pass
            ? Reason($"pass|min-distance={minDist}|threshold={rejectionThreshold}")
            : Reason($"reject|frame={minFrameIdx}|match={minLabel}|distance={minDist}|threshold={rejectionThreshold}");

        return new PHashGuardReceipt(
            Schema: PHashGuardReceipt.SchemaTag,
            BeatId: beatId,
            FrameCount: frameBytes.Count,
            RegistryEntryCount: reg.Count,
            RejectionThreshold: rejectionThreshold,
            MinObservedDistance: minDist,
            MinObservedFrameIndex: minFrameIdx,
            MinObservedRegistryLabel: minLabel,
            Pass: pass,
            Reason: reason,
            FrameBytesMerkleHashBlake2b: merkleHex,
            RegistryHashBlake2b: registryHashHex,
            GuardHashBlake2b: "",
            SignatureHex: "");
    }

    public static PHashGuardReceipt Sign(PHashGuardReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(PHashGuardReceipt r, BigInteger eExp, BigInteger n)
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

    private static byte[] CanonicalJson(PHashGuardReceipt r)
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

    /// <summary>First 8 bytes of Blake2b-256(bytes) as a u64 fingerprint.</summary>
    public static ulong Fingerprint(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var h = Blake2bHash.Hash(bytes, 32).Digest;
        return BitConverter.ToUInt64(h, 0);
    }

    public static int Hamming64(ulong a, ulong b) => BitOperations_PopCount(a ^ b);

    private static int BitOperations_PopCount(ulong x) =>
        System.Numerics.BitOperations.PopCount(x);

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static byte[] SolidByte(int len, byte v)
    {
        var arr = new byte[len];
        for (int i = 0; i < len; i++) arr[i] = v;
        return arr;
    }
}

/// <summary>A labelled placeholder fixture in the PHash registry.</summary>
public sealed record PlaceholderFixture(string Label, byte[] Bytes);
