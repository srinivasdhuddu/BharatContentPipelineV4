// Bharat Cinema OS · N8 sub-step N8.5 · BalFieldBundle + signer.
//
// Raw listener PCM is NOT carried — only its Blake2b-256. Replayable
// on demand from (GeometryHash, SourcesHash, GridHash, Seed,
// SceneNodeId) via BalSolver.Solve. Same discipline as N7 PcmBundle.
//
// Charter Rule 13: only SampleCount / StepCount on the surface.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bal.V1.Lattice;

public sealed record BalFieldBundle(
    string Schema,
    string SceneNodeId,
    string GeometryHashBlake2b,
    string SourcesHashBlake2b,
    string GridHashBlake2b,
    long   Seed,
    int    StepCount,
    int    SampleCount,
    string ListenerOutputHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bal.field.v1";
}

public static class BalFieldBundleSigner
{
    public const string Ns = "cinema.bal.field";

    public static BalFieldBundle Assemble(
        string sceneNodeId,
        string geometryHashBlake2b,
        string sourcesHashBlake2b,
        string gridHashBlake2b,
        long   seed,
        int    stepCount,
        int    sampleCount,
        string listenerOutputHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(sceneNodeId))            throw new InvalidOperationException(Reason("scene-node-id-empty"));
        if (string.IsNullOrEmpty(geometryHashBlake2b))         throw new InvalidOperationException(Reason("geometry-hash-empty"));
        if (string.IsNullOrEmpty(sourcesHashBlake2b))          throw new InvalidOperationException(Reason("sources-hash-empty"));
        if (string.IsNullOrEmpty(gridHashBlake2b))             throw new InvalidOperationException(Reason("grid-hash-empty"));
        if (stepCount   <= 0)                                  throw new InvalidOperationException(Reason("step-count-non-positive"));
        if (sampleCount <= 0)                                  throw new InvalidOperationException(Reason("sample-count-non-positive"));
        if (string.IsNullOrEmpty(listenerOutputHashBlake2b))   throw new InvalidOperationException(Reason("listener-output-hash-empty"));

        return new BalFieldBundle(
            Schema:                    BalFieldBundle.SchemaTag,
            SceneNodeId:               sceneNodeId,
            GeometryHashBlake2b:       geometryHashBlake2b,
            SourcesHashBlake2b:        sourcesHashBlake2b,
            GridHashBlake2b:           gridHashBlake2b,
            Seed:                      seed,
            StepCount:                 stepCount,
            SampleCount:               sampleCount,
            ListenerOutputHashBlake2b: listenerOutputHashBlake2b,
            BundleHashBlake2b:         "",
            SignatureHex:              "");
    }

    private static byte[] CanonicalJson(BalFieldBundle r)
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

    public static BalFieldBundle Sign(BalFieldBundle r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(BalFieldBundle r, BigInteger eExp, BigInteger n)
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
