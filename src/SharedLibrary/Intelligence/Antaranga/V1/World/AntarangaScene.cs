// Bharat Cinema OS · N10 sub-step N10.5 · AntarangaScene + signer.
//
// Raw geometry NOT carried — only GeometryGeneratorHashBlake2b.
// Replayable from (ResonanceHash, NativityLane, Seed) via
// AntarangaGenerator.Derive.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public sealed record AntarangaScene(
    string Schema,
    string ParentSoulRef,
    string ResonanceHashBlake2b,
    string NativityLane,
    long   Seed,
    int    StepCount,
    int    EntityCount,
    string LightingMotifCsv,
    string GeometryGeneratorHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.antaranga.scene.v1";
}

public static class AntarangaSceneSigner
{
    public const string Ns = "cinema.antaranga.scene";

    public static AntarangaScene Assemble(
        string parentSoulRef,
        string resonanceHashBlake2b,
        string nativityLane,
        long   seed,
        int    stepCount,
        int    entityCount,
        string lightingMotifCsv,
        string geometryGeneratorHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(parentSoulRef))         throw new InvalidOperationException(Reason("parent-soul-ref-empty"));
        if (string.IsNullOrEmpty(resonanceHashBlake2b))       throw new InvalidOperationException(Reason("resonance-hash-empty"));
        if (string.IsNullOrWhiteSpace(nativityLane))          throw new InvalidOperationException(Reason("nativity-lane-empty"));
        if (stepCount   <= 0)                                 throw new InvalidOperationException(Reason("step-count-non-positive"));
        if (entityCount <  0)                                 throw new InvalidOperationException(Reason("entity-count-negative"));
        if (string.IsNullOrEmpty(lightingMotifCsv))           throw new InvalidOperationException(Reason("lighting-motif-empty"));
        if (string.IsNullOrEmpty(geometryGeneratorHashBlake2b)) throw new InvalidOperationException(Reason("geometry-generator-hash-empty"));

        return new AntarangaScene(
            Schema:                       AntarangaScene.SchemaTag,
            ParentSoulRef:                parentSoulRef,
            ResonanceHashBlake2b:         resonanceHashBlake2b,
            NativityLane:                 nativityLane,
            Seed:                         seed,
            StepCount:                    stepCount,
            EntityCount:                  entityCount,
            LightingMotifCsv:             lightingMotifCsv,
            GeometryGeneratorHashBlake2b: geometryGeneratorHashBlake2b,
            BundleHashBlake2b:            "",
            SignatureHex:                 "");
    }

    private static byte[] CanonicalJson(AntarangaScene r)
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

    public static AntarangaScene Sign(AntarangaScene r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(AntarangaScene r, BigInteger eExp, BigInteger n)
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
