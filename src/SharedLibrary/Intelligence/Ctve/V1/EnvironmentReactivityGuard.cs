// Bharat Cinema OS - Epic CTVE-4 - EnvironmentReactivityGuard.
// Cinematic Truth Verification Engine, axis #4: "does the
// environment actually REACT to the declared narrative shift,
// or is it a flat backdrop with a marketing label?".
// Deterministic, no ML.
//
// Inputs:
//   meiReceipt   : signed MeiEnvironmentReceipt for this beat
//                  (LightDensity is the declared key-light /
//                  environment shift magnitude in [0,1])
//   frameBytes   : ordered frame byte arrays for the beat. Per
//                  vow 8 these are NOT decoded image rasters;
//                  per-frame "luminance" = mean(byte)/255.0.
//                  Sufficient to expose flat-environment
//                  substitution; a real luminance estimator can
//                  swap in behind the identical receipt shape.
//
// Algorithm:
//   - require beatId non-empty AND meiReceipt signed
//     AND meiReceipt.BeatId == beatId
//   - require >= 2 frames, uniform length, non-empty
//   - per-frame mean luminance = average byte / 255.0
//   - observed range = max - min over per-frame means
//   - required range = max(0, declared LightDensity) *
//     Sensitivity
//   - if declared < DeclarationFloor: PASS (static env by
//     design; nothing to enforce)
//   - else REJECT if observed range < required range
//     (CTVE DoD #6: static env under declared shift MUST trip)
//   - else PASS
//
// Ns cinema.ctve.env.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ctve.V1;

public static class EnvironmentReactivityGuard
{
    public const string Ns = "cinema.ctve.env";

    public static EnvironmentReactivityReceipt Inspect(
        string beatId,
        MeiEnvironmentReceipt meiReceipt,
        IReadOnlyList<byte[]> frameBytes,
        double declarationFloor = EnvironmentReactivityReceipt.DefaultDeclarationFloor,
        double sensitivity = EnvironmentReactivityReceipt.DefaultSensitivity)
    {
        if (string.IsNullOrWhiteSpace(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        ArgumentNullException.ThrowIfNull(meiReceipt);
        ArgumentNullException.ThrowIfNull(frameBytes);

        if (string.IsNullOrEmpty(meiReceipt.EnvironmentHashBlake2b) ||
            string.IsNullOrEmpty(meiReceipt.SignatureHex))
            throw new InvalidOperationException(Reason("mei-unsigned"));
        if (!string.Equals(meiReceipt.BeatId, beatId, StringComparison.Ordinal))
            throw new InvalidOperationException(
                Reason($"beat-mismatch|tensor={beatId}|mei={meiReceipt.BeatId}"));

        if (declarationFloor < 0.0 || declarationFloor > 1.0)
            throw new InvalidOperationException(Reason("declaration-floor-out-of-range|floor=" + declarationFloor.ToString("F6", CultureInfo.InvariantCulture)));
        if (sensitivity <= 0.0 || sensitivity > 1.0)
            throw new InvalidOperationException(Reason("sensitivity-out-of-range|sensitivity=" + sensitivity.ToString("F6", CultureInfo.InvariantCulture)));

        if (frameBytes.Count < 2)
            throw new InvalidOperationException(Reason("frames-insufficient|need>=2|got=" + frameBytes.Count.ToString(CultureInfo.InvariantCulture)));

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

        // Per-frame mean luminance.
        double minLum = double.PositiveInfinity;
        double maxLum = double.NegativeInfinity;
        var sbMer = new StringBuilder();
        for (int i = 0; i < frameBytes.Count; i++)
        {
            long sum = 0;
            var f = frameBytes[i];
            for (int j = 0; j < f.Length; j++) sum += f[j];
            double mean = sum / (double)(f.Length * 255);
            if (mean < minLum) minLum = mean;
            if (mean > maxLum) maxLum = mean;

            if (i > 0) sbMer.Append('|');
            sbMer.Append(Convert.ToHexString(Blake2bHash.Hash(f, 32).Digest));
        }
        double range = maxLum - minLum;
        string merkleHex = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(sbMer.ToString()), 32).Digest);

        double declared = Math.Max(0.0, meiReceipt.LightDensity);
        double required = declared * sensitivity;

        bool pass;
        string reason;
        if (declared < declarationFloor)
        {
            pass = true;
            reason = Reason($"pass|declared-below-floor|declared={declared.ToString("F6", CultureInfo.InvariantCulture)}|floor={declarationFloor.ToString("F6", CultureInfo.InvariantCulture)}");
        }
        else if (range < required)
        {
            pass = false;
            reason = Reason($"reject|flat-under-declared-shift|declared={declared.ToString("F6", CultureInfo.InvariantCulture)}|range={range.ToString("F6", CultureInfo.InvariantCulture)}|required={required.ToString("F6", CultureInfo.InvariantCulture)}");
        }
        else
        {
            pass = true;
            reason = Reason($"pass|declared={declared.ToString("F6", CultureInfo.InvariantCulture)}|range={range.ToString("F6", CultureInfo.InvariantCulture)}|required={required.ToString("F6", CultureInfo.InvariantCulture)}");
        }

        return new EnvironmentReactivityReceipt(
            Schema: EnvironmentReactivityReceipt.SchemaTag,
            BeatId: beatId,
            FrameCount: frameBytes.Count,
            DeclaredLightDensity: declared,
            DeclarationFloor: declarationFloor,
            Sensitivity: sensitivity,
            MinFrameLuminance: minLum,
            MaxFrameLuminance: maxLum,
            LuminanceRange: range,
            RequiredLuminanceRange: required,
            Pass: pass,
            Reason: reason,
            FrameBytesMerkleHashBlake2b: merkleHex,
            MeiEnvironmentHashBlake2b: meiReceipt.EnvironmentHashBlake2b,
            GuardHashBlake2b: "",
            SignatureHex: "");
    }

    public static EnvironmentReactivityReceipt Sign(EnvironmentReactivityReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(EnvironmentReactivityReceipt r, BigInteger eExp, BigInteger n)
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

    private static byte[] CanonicalJson(EnvironmentReactivityReceipt r)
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
