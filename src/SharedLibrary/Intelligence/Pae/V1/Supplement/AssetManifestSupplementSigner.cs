// Bharat Cinema OS · Tier 6.17 — AssetManifest Supplemental Lineage.
//
// Closes TASK_ASSETMANIFEST_PROVENANCE_LICENSING by attaching three
// additive non-breaking lineage facets to an existing Pae/V1
// AssetManifest (bound by RequestHashBlake2b — Law 15, no edit to the
// pre-shipped record):
//
//   S-1 per-stage seeds      (image / shape / paint / rig + git sha)
//   S-2 licensing chain      (N stages + reduced min-grant)
//   Q1  reference render     (sibling PNG declaration; resolution+engine)
//
// All three are signed into ONE supplement record. Verify re-derives
// the licensing-min-grant lattice reduction and the canonical-JSON
// hash; tampering ANY leaf field breaks signature.
//
// Pure-static. Charter RSA fixture D=2753, E=17, N=3233.
// Reason-trace Ns "cinema.pae.manifest.supplement".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1.Supplement;

// ── S-1 per-stage seed ledger ───────────────────────────────────────
public sealed record AssetStageProvenance(
    string ImageSeed,
    string ShapeSeed,
    string PaintSeed,
    string RigSeed,
    string PipelineGitSha)
{
    public const string SchemaTag = "cinema.pae.stage.provenance.v1";
}

// ── S-2 licensing-chain stage + commercial-grant lattice ────────────
/// <summary>
/// Commercial-use grant rank — lower ordinal = MORE permissive.
/// MinGrant reducer takes MAX ordinal across the chain (most restrictive).
/// </summary>
public enum CommercialGrantRank
{
    Allowed                  = 1,
    AllowedWithRestrictions  = 2,
    Conditional              = 3,
    NonCommercial            = 4,
    Disallowed               = 5,
}

public sealed record LicensingStage(
    string Stage,                         // "image" | "shape" | "paint" | "rig" | "retarget"
    string Model,                         // e.g. "Hunyuan3D-Shape-2.1"
    string License,                       // SPDX-ish; e.g. "Apache-2.0"
    CommercialGrantRank CommercialUse,
    string Notes)
{
    public const string SchemaTag = "cinema.pae.licensing.stage.v1";
}

// ── Q1 reference-render sibling declaration ─────────────────────────
public enum ReferenceRenderEngine
{
    EeveeNext = 1,
    Cycles    = 2,
}

public sealed record ReferenceRender(
    string Resolution,
    ReferenceRenderEngine Engine,
    string SiblingPngSha256Hex)
{
    public const string SchemaTag = "cinema.pae.reference.render.v1";
    public const string Res1080p  = "1080p";
    public const string Res4K     = "4K";
}

// ── Supplement record ────────────────────────────────────────────────
public sealed record AssetManifestSupplement(
    string                          Schema,
    string                          RequestHashBlake2b,
    AssetStageProvenance            StageProvenance,
    ImmutableArray<LicensingStage>  LicensingChain,
    CommercialGrantRank             LicensingChainMinGrant,
    ReferenceRender                 ReferenceRender,
    string                          SupplementHashBlake2b,
    string                          SignatureHex)
{
    public const string SchemaTag      = "cinema.pae.manifest.supplement.v1";
    public const int    MinChainStages = 1;
}

public static class LicensingChainReducer
{
    public const string Ns = "cinema.pae.licensing.reducer";

    /// <summary>
    /// Returns the MOST RESTRICTIVE commercial-use grant in the chain
    /// (highest ordinal). Deterministic; pure-static.
    /// </summary>
    public static CommercialGrantRank ComputeMinGrant(IReadOnlyList<LicensingStage> stages)
    {
        ArgumentNullException.ThrowIfNull(stages);
        if (stages.Count == 0)
            throw new InvalidOperationException(Reason("chain-empty"));
        var worst = CommercialGrantRank.Allowed;
        foreach (var s in stages)
        {
            ArgumentNullException.ThrowIfNull(s);
            if (!Enum.IsDefined(typeof(CommercialGrantRank), s.CommercialUse))
                throw new InvalidOperationException(Reason($"grant-undef|{(int)s.CommercialUse}"));
            if ((int)s.CommercialUse > (int)worst) worst = s.CommercialUse;
        }
        return worst;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class AssetManifestSupplementSigner
{
    public const string Ns = "cinema.pae.manifest.supplement";

    public static AssetManifestSupplement Mint(
        string requestHashBlake2b,
        AssetStageProvenance stageProvenance,
        IReadOnlyList<LicensingStage> licensingChain,
        ReferenceRender referenceRender,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(requestHashBlake2b))
            throw new InvalidOperationException(Reason("request-hash-empty"));
        ArgumentNullException.ThrowIfNull(stageProvenance);
        ArgumentNullException.ThrowIfNull(licensingChain);
        ArgumentNullException.ThrowIfNull(referenceRender);

        ValidateStageProvenance(stageProvenance);
        ValidateReferenceRender(referenceRender);

        if (licensingChain.Count < AssetManifestSupplement.MinChainStages)
            throw new InvalidOperationException(Reason("chain-too-short"));
        string prev = "";
        foreach (var s in licensingChain)
        {
            ArgumentNullException.ThrowIfNull(s);
            if (string.IsNullOrWhiteSpace(s.Stage))   throw new InvalidOperationException(Reason("stage-blank"));
            if (string.IsNullOrWhiteSpace(s.Model))   throw new InvalidOperationException(Reason("model-blank"));
            if (string.IsNullOrWhiteSpace(s.License)) throw new InvalidOperationException(Reason("license-blank"));
            if (string.CompareOrdinal(s.Stage, prev) <= 0)
                throw new InvalidOperationException(Reason($"chain-not-strict-asc|{s.Stage}"));
            prev = s.Stage;
        }

        var minGrant = LicensingChainReducer.ComputeMinGrant(licensingChain);

        var draft = new AssetManifestSupplement(
            Schema:                  AssetManifestSupplement.SchemaTag,
            RequestHashBlake2b:      requestHashBlake2b,
            StageProvenance:         stageProvenance,
            LicensingChain:          licensingChain.ToImmutableArray(),
            LicensingChainMinGrant:  minGrant,
            ReferenceRender:         referenceRender,
            SupplementHashBlake2b:   "",
            SignatureHex:            "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            SupplementHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AssetManifestSupplement r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != AssetManifestSupplement.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.SupplementHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (string.IsNullOrEmpty(r.RequestHashBlake2b)) return false;
        if (r.StageProvenance is null || r.ReferenceRender is null) return false;
        if (r.LicensingChain.IsDefault || r.LicensingChain.Length < AssetManifestSupplement.MinChainStages) return false;

        CommercialGrantRank expectedMinGrant;
        try { expectedMinGrant = LicensingChainReducer.ComputeMinGrant(r.LicensingChain); }
        catch { return false; }
        if (expectedMinGrant != r.LicensingChainMinGrant) return false;

        string prev = "";
        foreach (var s in r.LicensingChain)
        {
            if (s is null) return false;
            if (string.CompareOrdinal(s.Stage, prev) <= 0) return false;
            prev = s.Stage;
        }

        var draft = r with { SupplementHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.SupplementHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    private static void ValidateStageProvenance(AssetStageProvenance p)
    {
        if (string.IsNullOrWhiteSpace(p.ImageSeed))      throw new InvalidOperationException(Reason("image-seed-blank"));
        if (string.IsNullOrWhiteSpace(p.ShapeSeed))      throw new InvalidOperationException(Reason("shape-seed-blank"));
        if (string.IsNullOrWhiteSpace(p.PaintSeed))      throw new InvalidOperationException(Reason("paint-seed-blank"));
        if (string.IsNullOrWhiteSpace(p.RigSeed))        throw new InvalidOperationException(Reason("rig-seed-blank"));
        if (string.IsNullOrWhiteSpace(p.PipelineGitSha)) throw new InvalidOperationException(Reason("pipeline-git-sha-blank"));
    }

    private static void ValidateReferenceRender(ReferenceRender r)
    {
        if (r.Resolution != ReferenceRender.Res1080p &&
            r.Resolution != ReferenceRender.Res4K)
            throw new InvalidOperationException(Reason($"resolution-unsupported|{r.Resolution}"));
        if (!Enum.IsDefined(typeof(ReferenceRenderEngine), r.Engine))
            throw new InvalidOperationException(Reason($"engine-undef|{(int)r.Engine}"));
        if (string.IsNullOrWhiteSpace(r.SiblingPngSha256Hex))
            throw new InvalidOperationException(Reason("sibling-png-sha-blank"));
        if (r.SiblingPngSha256Hex.Length != 64)
            throw new InvalidOperationException(Reason($"sibling-png-sha-len|{r.SiblingPngSha256Hex.Length}"));
    }

    private static byte[] CanonicalJson(AssetManifestSupplement r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",       r.Schema);
            w.WriteString("request_hash", r.RequestHashBlake2b);

            w.WriteStartObject("stage_provenance");
            w.WriteString("image_seed",       r.StageProvenance.ImageSeed);
            w.WriteString("shape_seed",       r.StageProvenance.ShapeSeed);
            w.WriteString("paint_seed",       r.StageProvenance.PaintSeed);
            w.WriteString("rig_seed",         r.StageProvenance.RigSeed);
            w.WriteString("pipeline_git_sha", r.StageProvenance.PipelineGitSha);
            w.WriteEndObject();

            w.WriteStartArray("licensing_chain");
            foreach (var s in r.LicensingChain)
            {
                w.WriteStartObject();
                w.WriteString("stage",          s.Stage);
                w.WriteString("model",          s.Model);
                w.WriteString("license",        s.License);
                w.WriteNumber("commercial_use", (int)s.CommercialUse);
                w.WriteString("notes",          s.Notes ?? "");
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteNumber("licensing_chain_min_grant", (int)r.LicensingChainMinGrant);

            w.WriteStartObject("reference_render");
            w.WriteString("resolution",         r.ReferenceRender.Resolution);
            w.WriteNumber("engine",             (int)r.ReferenceRender.Engine);
            w.WriteString("sibling_png_sha256", r.ReferenceRender.SiblingPngSha256Hex);
            w.WriteEndObject();

            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
