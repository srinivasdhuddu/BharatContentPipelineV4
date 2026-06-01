// Bharat Cinema OS · Tier 2.19 · AssetManifestProvenanceSigner.
//
// Binds 6 provenance fields to an existing V1 AssetManifest (referenced
// by its RequestHashBlake2b). Content id = Blake2b-256(modelHash ||
// seedHex || promptHash || parentRequestHash). Charter RSA signing
// (D=2753, E=17, N=3233 fixture). Ns "cinema.pae.manifest.provenance".
// Pure-static.

using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1.Provenance;

public static class AssetManifestProvenanceSigner
{
    public const string Ns = "cinema.pae.manifest.provenance";

    public static string ComputeContentId(
        string generationModelIdBlake2b,
        string generationSeedHex,
        string promptCanonicalHashBlake2b,
        string parentAssetRequestHashBlake2b)
    {
        if (string.IsNullOrEmpty(generationModelIdBlake2b))
            throw new InvalidOperationException(Reason("model-id-empty"));
        if (string.IsNullOrEmpty(generationSeedHex))
            throw new InvalidOperationException(Reason("seed-hex-empty"));
        if (string.IsNullOrEmpty(promptCanonicalHashBlake2b))
            throw new InvalidOperationException(Reason("prompt-hash-empty"));
        var parent = parentAssetRequestHashBlake2b ?? AssetManifestProvenance.GenesisParentMarker;
        var key    = $"{generationModelIdBlake2b}|{generationSeedHex}|{promptCanonicalHashBlake2b}|{parent}";
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static AssetManifestProvenance Mint(
        string requestHashBlake2b,
        string generationModelIdBlake2b,
        string generationSeedHex,
        string promptCanonicalHashBlake2b,
        string? parentAssetRequestHashBlake2b,
        int    nativityLaneOrdinal,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(requestHashBlake2b))
            throw new InvalidOperationException(Reason("request-hash-empty"));
        if (nativityLaneOrdinal < AssetManifestProvenance.NativityLaneMin ||
            nativityLaneOrdinal > AssetManifestProvenance.NativityLaneMax)
            throw new InvalidOperationException(Reason($"nativity-lane-out-of-range|{nativityLaneOrdinal}"));

        var parent = parentAssetRequestHashBlake2b ?? AssetManifestProvenance.GenesisParentMarker;
        var cid    = ComputeContentId(generationModelIdBlake2b, generationSeedHex, promptCanonicalHashBlake2b, parent);

        var draft = new AssetManifestProvenance(
            Schema:                        AssetManifestProvenance.SchemaTag,
            RequestHashBlake2b:            requestHashBlake2b,
            GenerationModelIdBlake2b:      generationModelIdBlake2b,
            GenerationSeedHex:             generationSeedHex,
            PromptCanonicalHashBlake2b:    promptCanonicalHashBlake2b,
            ParentAssetRequestHashBlake2b: parent,
            ContentIdBlake2b:              cid,
            NativityLaneOrdinal:           nativityLaneOrdinal,
            ProvenanceHashBlake2b:         "",
            SignatureHex:                  "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ProvenanceHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", System.Globalization.CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AssetManifestProvenance r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != AssetManifestProvenance.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.ProvenanceHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.NativityLaneOrdinal < AssetManifestProvenance.NativityLaneMin ||
            r.NativityLaneOrdinal > AssetManifestProvenance.NativityLaneMax) return false;

        var expectedCid = ComputeContentId(
            r.GenerationModelIdBlake2b,
            r.GenerationSeedHex,
            r.PromptCanonicalHashBlake2b,
            r.ParentAssetRequestHashBlake2b);
        if (!string.Equals(expectedCid, r.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = r with { ProvenanceHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ProvenanceHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(AssetManifestProvenance r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                            r.Schema);
            w.WriteString("request_hash",                      r.RequestHashBlake2b);
            w.WriteString("generation_model_id",               r.GenerationModelIdBlake2b);
            w.WriteString("generation_seed_hex",               r.GenerationSeedHex);
            w.WriteString("prompt_canonical_hash",             r.PromptCanonicalHashBlake2b);
            w.WriteString("parent_asset_request_hash",         r.ParentAssetRequestHashBlake2b);
            w.WriteString("content_id",                        r.ContentIdBlake2b);
            w.WriteNumber("nativity_lane_ordinal",             r.NativityLaneOrdinal);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
