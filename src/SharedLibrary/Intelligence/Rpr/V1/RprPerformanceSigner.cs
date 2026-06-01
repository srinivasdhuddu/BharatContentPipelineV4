// Bharat Cinema OS · E44 — RPR signer + fixture runtime.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rpr.V1;

public static class RprPerformanceSigner
{
    public const string Ns = "cinema.rpr.performance";

    private static readonly HashSet<string> AllowedBackends = new(StringComparer.Ordinal)
    {
        RprPerformanceReceipt.BackendFixture,
        RprPerformanceReceipt.BackendBlender,
    };

    public static RprPerformanceReceipt Assemble(
        string shotId,
        string embodimentId,
        int framesPerSecond,
        string backendKind,
        ImmutableArray<RprFrame> frames)
    {
        if (string.IsNullOrWhiteSpace(shotId)) throw new InvalidOperationException(Reason("shot-id-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId)) throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (framesPerSecond <= 0) throw new InvalidOperationException(Reason("fps-non-positive"));
        if (string.IsNullOrWhiteSpace(backendKind) || !AllowedBackends.Contains(backendKind))
            throw new InvalidOperationException(Reason("backend-kind-unknown"));
        if (frames.IsDefault) throw new InvalidOperationException(Reason("frames-default"));
        if (frames.Length == 0) throw new InvalidOperationException(Reason("frames-empty"));

        for (var i = 0; i < frames.Length; i++)
        {
            var f = frames[i];
            if (f.FrameIndex != i) throw new InvalidOperationException(Reason("frame-index-non-monotonic"));
            if (string.IsNullOrWhiteSpace(f.RigStateHashBlake2b)) throw new InvalidOperationException(Reason("rig-state-hash-empty"));
            if (string.IsNullOrWhiteSpace(f.LipsyncVisemeCurveHashBlake2b)) throw new InvalidOperationException(Reason("lipsync-hash-empty"));
        }

        var frameMerkle = ComputeFrameMerkle(frames);
        var lipsyncAgg = ComputeLipsyncAggregate(frames);

        return new RprPerformanceReceipt(
            Schema: RprPerformanceReceipt.SchemaTag,
            ShotId: shotId,
            EmbodimentId: embodimentId,
            FrameCount: frames.Length,
            FramesPerSecond: framesPerSecond,
            BackendKind: backendKind,
            FrameMerkleHashBlake2b: frameMerkle,
            LipsyncCurveAggregateHashBlake2b: lipsyncAgg,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static string ComputeFrameMerkle(ImmutableArray<RprFrame> frames)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < frames.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(frames[i].RigStateHashBlake2b).Append('+').Append(frames[i].LipsyncVisemeCurveHashBlake2b);
        }
        var hash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);
        return Convert.ToHexString(hash.Digest);
    }

    public static string ComputeLipsyncAggregate(ImmutableArray<RprFrame> frames)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < frames.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(frames[i].LipsyncVisemeCurveHashBlake2b);
        }
        var hash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(RprPerformanceReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static RprPerformanceReceipt Sign(RprPerformanceReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RprPerformanceReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

/// <summary>
/// Deterministic fixture runtime: derives rig-state + lipsync-curve
/// hashes per frame from (shotId, embodimentId, frameIndex). Stand-in
/// for the real Blender rigged-character runtime (operator-boundary).
/// </summary>
public static class RprFixtureRuntime
{
    public const string Ns = "cinema.rpr.fixture";

    public static ImmutableArray<RprFrame> Render(string shotId, string embodimentId, int frameCount)
    {
        if (string.IsNullOrWhiteSpace(shotId)) throw new InvalidOperationException(Reason("shot-id-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId)) throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (frameCount <= 0) throw new InvalidOperationException(Reason("frame-count-non-positive"));

        var b = ImmutableArray.CreateBuilder<RprFrame>(frameCount);
        for (var i = 0; i < frameCount; i++)
        {
            var rig = HexHash("rpr.rig:" + shotId + ":" + embodimentId + ":" + i);
            var lip = HexHash("rpr.lipsync:" + shotId + ":" + embodimentId + ":" + i);
            b.Add(new RprFrame(i, rig, lip));
        }
        return b.ToImmutable();
    }

    private static string HexHash(string payload)
    {
        var bytes = Encoding.UTF8.GetBytes(payload);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
