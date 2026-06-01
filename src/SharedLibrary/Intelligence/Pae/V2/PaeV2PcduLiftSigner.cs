// Bharat Cinema OS · Tier 2.15 · Pae V2 PCDU lift signer.
//
// Pure-static signer for Pae→PCDU content-addressed lift. Mint per
// archetype assembles Cid = Blake2b-256(kindOrdinal || inputsHash ||
// manifestHash), and Mint bundle enforces all 7 ordinal kinds in
// pinned order with proper Cid chain (genesis prev = empty).
//
// Ns "cinema.pae.v2.pcdu-lift".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V2;

public static class PaeV2PcduLiftSigner
{
    public const string Ns = "cinema.pae.v2.pcdu-lift";

    public static readonly IReadOnlyList<PaeArchetypeKind> LockedKindOrder = new[]
    {
        PaeArchetypeKind.Humanoid,
        PaeArchetypeKind.Quadruped,
        PaeArchetypeKind.Reptile,
        PaeArchetypeKind.Bird,
        PaeArchetypeKind.Prop,
        PaeArchetypeKind.Material,
        PaeArchetypeKind.SceneComposer,
    };

    public static string ComputeContentId(
        PaeArchetypeKind kind,
        string proceduralInputsHashBlake2b,
        string assetManifestHashBlake2b)
    {
        if (string.IsNullOrEmpty(proceduralInputsHashBlake2b))
            throw new InvalidOperationException(Reason("inputs-hash-empty"));
        if (string.IsNullOrEmpty(assetManifestHashBlake2b))
            throw new InvalidOperationException(Reason("manifest-hash-empty"));
        var key = $"{(int)kind}|{proceduralInputsHashBlake2b}|{assetManifestHashBlake2b}";
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static PaeV2ArchetypeReceipt MintArchetype(
        PaeArchetypeKind kind,
        string proceduralInputsHashBlake2b,
        string assetManifestHashBlake2b,
        string prevContentIdBlake2b,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var ordinal = (int)kind;
        if (ordinal < 0 || ordinal > 6)
            throw new InvalidOperationException(Reason($"kind-ordinal-out-of-range|{ordinal}"));
        if (ordinal == 0 && !string.IsNullOrEmpty(prevContentIdBlake2b))
            throw new InvalidOperationException(Reason("genesis-prev-cid-nonempty"));
        if (ordinal > 0 && string.IsNullOrEmpty(prevContentIdBlake2b))
            throw new InvalidOperationException(Reason("non-genesis-prev-cid-empty"));

        var cid = ComputeContentId(kind, proceduralInputsHashBlake2b, assetManifestHashBlake2b);

        var draft = new PaeV2ArchetypeReceipt(
            Schema:                      PaeV2ArchetypeReceipt.SchemaTag,
            Kind:                        kind,
            KindName:                    kind.ToString(),
            KindOrdinal:                 ordinal,
            ProceduralInputsHashBlake2b: proceduralInputsHashBlake2b,
            AssetManifestHashBlake2b:    assetManifestHashBlake2b,
            ContentIdBlake2b:            cid,
            PrevContentIdBlake2b:        prevContentIdBlake2b,
            ReceiptHashBlake2b:          "",
            SignatureHex:                "");

        var bytes = CanonicalJsonReceipt(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static PaeV2PcduLiftBundle MintBundle(
        IReadOnlyList<PaeV2ArchetypeReceipt> archetypes,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(archetypes);
        if (archetypes.Count != PaeV2PcduLiftBundle.LockedArchetypeCount)
            throw new InvalidOperationException(Reason($"archetype-count-drift|{archetypes.Count}"));

        for (var i = 0; i < archetypes.Count; i++)
        {
            var r = archetypes[i];
            if (r is null)
                throw new InvalidOperationException(Reason($"archetype-null|{i}"));
            if (r.Kind != LockedKindOrder[i])
                throw new InvalidOperationException(Reason($"kind-order-drift|pos-{i}|expected-{LockedKindOrder[i]}|got-{r.Kind}"));
            if (r.KindOrdinal != i)
                throw new InvalidOperationException(Reason($"kind-ordinal-mismatch|pos-{i}"));
            if (i == 0 && !string.IsNullOrEmpty(r.PrevContentIdBlake2b))
                throw new InvalidOperationException(Reason("bundle-genesis-prev-cid-nonempty"));
            if (i > 0 && !string.Equals(r.PrevContentIdBlake2b, archetypes[i - 1].ContentIdBlake2b, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Reason($"prev-cid-chain-broken|pos-{i}"));
            if (!VerifyArchetype(r, eExp, n))
                throw new InvalidOperationException(Reason($"archetype-sig-invalid|pos-{i}"));
        }

        var listKey = string.Join("|", archetypes.Select(a => $"{a.KindOrdinal}:{a.ContentIdBlake2b}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);

        var draft = new PaeV2PcduLiftBundle(
            Schema:                   PaeV2PcduLiftBundle.SchemaTag,
            Archetypes:               archetypes,
            ArchetypeCount:           archetypes.Count,
            ArchetypeListHashBlake2b: Convert.ToHexString(listHash.Digest),
            BundleHashBlake2b:        "",
            SignatureHex:             "");

        var bytes = CanonicalJsonBundle(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyArchetype(PaeV2ArchetypeReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.Schema != PaeV2ArchetypeReceipt.SchemaTag) return false;
        if (r.KindOrdinal != (int)r.Kind) return false;
        if (!string.Equals(r.KindName, r.Kind.ToString(), StringComparison.Ordinal)) return false;
        var expectedCid = ComputeContentIdSafe(r);
        if (expectedCid is null) return false;
        if (!string.Equals(expectedCid, r.ContentIdBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        var bytes = CanonicalJsonReceipt(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static bool VerifyBundle(PaeV2PcduLiftBundle b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (b.Schema != PaeV2PcduLiftBundle.SchemaTag) return false;
        if (b.ArchetypeCount != PaeV2PcduLiftBundle.LockedArchetypeCount) return false;
        if (b.Archetypes.Count != b.ArchetypeCount) return false;
        if (string.IsNullOrEmpty(b.ArchetypeListHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.BundleHashBlake2b))        return false;
        if (string.IsNullOrEmpty(b.SignatureHex))             return false;

        for (var i = 0; i < b.Archetypes.Count; i++)
        {
            var r = b.Archetypes[i];
            if (r.Kind != LockedKindOrder[i]) return false;
            if (i == 0 && !string.IsNullOrEmpty(r.PrevContentIdBlake2b)) return false;
            if (i > 0 && !string.Equals(r.PrevContentIdBlake2b, b.Archetypes[i - 1].ContentIdBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!VerifyArchetype(r, eExp, n)) return false;
        }

        var listKey = string.Join("|", b.Archetypes.Select(a => $"{a.KindOrdinal}:{a.ContentIdBlake2b}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);
        if (!string.Equals(Convert.ToHexString(listHash.Digest), b.ArchetypeListHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJsonBundle(b);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static string? ComputeContentIdSafe(PaeV2ArchetypeReceipt r)
    {
        if (string.IsNullOrEmpty(r.ProceduralInputsHashBlake2b)) return null;
        if (string.IsNullOrEmpty(r.AssetManifestHashBlake2b))    return null;
        return ComputeContentId(r.Kind, r.ProceduralInputsHashBlake2b, r.AssetManifestHashBlake2b);
    }

    private static byte[] CanonicalJsonReceipt(PaeV2ArchetypeReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }

    private static byte[] CanonicalJsonBundle(PaeV2PcduLiftBundle b)
    {
        var stripped = b with { BundleHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }
}
