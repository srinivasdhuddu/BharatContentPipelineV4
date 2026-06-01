// Bharat Cinema OS · Phase A sub-step A.1 · RenderDispatchPlan signer.
//
// Pattern matches UpcPerformancePlanSigner exactly:
//   canonical JSON (strip DispatchHash + Signature) → Blake2b-256
//   → BigInteger mod N → RsaModularSign.Sign → hex.
//
// Ns "cinema.upc.dispatch". Reason format "{Ns}|{detail}".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Upc.V1.Dispatch;

public static class RenderDispatchPlanSigner
{
    public const string Ns = "cinema.upc.dispatch";

    public static RenderDispatchPlan Assemble(
        string sourcePlanHashBlake2b,
        string storyNodeId,
        string nativityLane,
        string embodimentId,
        string beatId,
        string framesInputHashBlake2b,
        string motionInputHashBlake2b,
        string speechInputHashBlake2b,
        string muxInputHashBlake2b,
        string assetsManifestHashBlake2b)
    {
        if (string.IsNullOrEmpty(sourcePlanHashBlake2b))
            throw new InvalidOperationException(Reason("source-plan-hash-empty"));
        if (string.IsNullOrWhiteSpace(storyNodeId))
            throw new InvalidOperationException(Reason("story-node-empty"));
        if (string.IsNullOrWhiteSpace(nativityLane))
            throw new InvalidOperationException(Reason("nativity-lane-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId))
            throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (string.IsNullOrWhiteSpace(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrEmpty(framesInputHashBlake2b))
            throw new InvalidOperationException(Reason("frames-input-hash-empty"));
        if (string.IsNullOrEmpty(motionInputHashBlake2b))
            throw new InvalidOperationException(Reason("motion-input-hash-empty"));
        if (string.IsNullOrEmpty(speechInputHashBlake2b))
            throw new InvalidOperationException(Reason("speech-input-hash-empty"));
        if (string.IsNullOrEmpty(muxInputHashBlake2b))
            throw new InvalidOperationException(Reason("mux-input-hash-empty"));
        if (string.IsNullOrEmpty(assetsManifestHashBlake2b))
            throw new InvalidOperationException(Reason("assets-manifest-hash-empty"));

        return new RenderDispatchPlan(
            Schema: RenderDispatchPlan.SchemaTag,
            SourcePlanHashBlake2b: sourcePlanHashBlake2b,
            StoryNodeId: storyNodeId,
            NativityLane: nativityLane,
            EmbodimentId: embodimentId,
            BeatId: beatId,
            FramesInputHashBlake2b: framesInputHashBlake2b,
            MotionInputHashBlake2b: motionInputHashBlake2b,
            SpeechInputHashBlake2b: speechInputHashBlake2b,
            MuxInputHashBlake2b: muxInputHashBlake2b,
            AssetsManifestHashBlake2b: assetsManifestHashBlake2b,
            DispatchHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(RenderDispatchPlan r)
    {
        var stripped = r with { DispatchHashBlake2b = "", SignatureHex = "" };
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

    public static RenderDispatchPlan Sign(RenderDispatchPlan r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            DispatchHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RenderDispatchPlan r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.DispatchHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.DispatchHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
