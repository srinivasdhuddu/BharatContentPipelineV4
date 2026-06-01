// Bharat Cinema OS · N9 sub-step N9.5 · PoseTrackBundle + signer.
//
// Raw pose track is NOT carried — only its Blake2b-256. Replayable
// on demand from (ManifestHash, ProportionsHash, VerbId,
// IntensityBp, DurationMilli, Seed, SceneNodeId). Same discipline
// as N7 PcmBundle and N8 BalFieldBundle.
//
// Charter Rule 13: only StepCount / ChannelCount / PoseSampleCount.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Kvl.V1.Library;

public sealed record PoseTrackBundle(
    string Schema,
    string SceneNodeId,
    string ManifestHashBlake2b,
    string ProportionsHashBlake2b,
    string VerbId,
    int    IntensityBp,
    int    DurationMilli,
    long   Seed,
    int    StepCount,
    int    ChannelCount,
    int    PoseSampleCount,
    string PoseTrackHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.kvl.posetrack.v1";
}

public static class PoseTrackBundleSigner
{
    public const string Ns = "cinema.kvl.posetrack";

    public static PoseTrackBundle Assemble(
        string sceneNodeId,
        string manifestHashBlake2b,
        string proportionsHashBlake2b,
        string verbId,
        int    intensityBp,
        int    durationMilli,
        long   seed,
        int    stepCount,
        int    channelCount,
        int    poseSampleCount,
        string poseTrackHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(sceneNodeId))             throw new InvalidOperationException(Reason("scene-node-id-empty"));
        if (string.IsNullOrEmpty(manifestHashBlake2b))          throw new InvalidOperationException(Reason("manifest-hash-empty"));
        if (string.IsNullOrEmpty(proportionsHashBlake2b))       throw new InvalidOperationException(Reason("proportions-hash-empty"));
        if (string.IsNullOrWhiteSpace(verbId))                  throw new InvalidOperationException(Reason("verb-id-empty"));
        if (intensityBp   < 0 || intensityBp > 10000)           throw new InvalidOperationException(Reason("intensity-out-of-range"));
        if (durationMilli <= 0)                                 throw new InvalidOperationException(Reason("duration-non-positive"));
        if (stepCount       <= 0)                               throw new InvalidOperationException(Reason("step-count-non-positive"));
        if (channelCount    <= 0)                               throw new InvalidOperationException(Reason("channel-count-non-positive"));
        if (poseSampleCount <= 0)                               throw new InvalidOperationException(Reason("pose-sample-count-non-positive"));
        if (string.IsNullOrEmpty(poseTrackHashBlake2b))         throw new InvalidOperationException(Reason("pose-track-hash-empty"));

        return new PoseTrackBundle(
            Schema:                 PoseTrackBundle.SchemaTag,
            SceneNodeId:            sceneNodeId,
            ManifestHashBlake2b:    manifestHashBlake2b,
            ProportionsHashBlake2b: proportionsHashBlake2b,
            VerbId:                 verbId,
            IntensityBp:            intensityBp,
            DurationMilli:          durationMilli,
            Seed:                   seed,
            StepCount:              stepCount,
            ChannelCount:           channelCount,
            PoseSampleCount:        poseSampleCount,
            PoseTrackHashBlake2b:   poseTrackHashBlake2b,
            BundleHashBlake2b:      "",
            SignatureHex:           "");
    }

    private static byte[] CanonicalJson(PoseTrackBundle r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static PoseTrackBundle Sign(PoseTrackBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PoseTrackBundle r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
