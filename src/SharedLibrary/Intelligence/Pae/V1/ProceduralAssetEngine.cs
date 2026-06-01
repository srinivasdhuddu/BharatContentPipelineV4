// Bharat Cinema OS - ProceduralAssetEngine - The artist surface.
//
// Pure-static facade promised in
// src/MyBrotherMemory/13_PROCEDURAL_ASSET_NOTE.md §3.1.
//
// Single named entry point for "RCOS is the artist":
//
//     var (script, manifest) = ProceduralAssetEngine.Emit(request, d, e, n);
//
// The engine:
//   1. Verifies the AssetRequest signature (refuses if not signed
//      by the operator's key under the supplied (e, n) pair).
//   2. Dispatches on ArchetypeKind:
//        - Humanoid  -> HumanoidProportionsKernel.Derive +
//                       HumanoidBmeshEmitter.Emit.
//        - others    -> refused explicitly (vow-18 truthful
//                       verdict; no silent placeholder).
//   3. Hashes the emitted Python script with Blake2b-256.
//   4. Builds an AssetManifest binding (RequestHash, ScriptHash,
//      shape-key catalog schema, viseme + emotion channel counts,
//      .blend path hint, createdUtc) and signs it.
//
// Determinism contract: identical (signed request, fixture triple)
// -> identical (script bytes, manifest hash, manifest signature).
//
// The runner that actually executes the script under Blender is
// a separate concern (gated on RUN_REAL_RENDER=1 / xvfb-run); the
// engine itself is pure-static and CI-safe without Blender on the
// host.
//
// Reason-trace Ns = "rcos.pae.engine".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Result of ProceduralAssetEngine.Emit. The Python script is the
/// deterministic bpy text the runner executes; the manifest is
/// the signed receipt that binds it to the request.
/// </summary>
public sealed record EngineEmission(
    string PythonScript,
    AssetManifest Manifest);

public static class ProceduralAssetEngine
{
    public const string Ns = "rcos.pae.engine";

    /// <summary>
    /// The artist. Given a signed AssetRequest + RSA triple, returns
    /// the deterministic Python script + signed AssetManifest.
    /// Throws with reason-trace prefix on every refusal axis.
    /// </summary>
    public static EngineEmission Emit(AssetRequest signedRequest, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);

        if (!AssetRequestSigner.Verify(signedRequest, eExp, n))
            throw new InvalidOperationException(Reason("request-unverified"));

        return signedRequest.Archetype switch
        {
            ArchetypeKind.Humanoid        => EmitHumanoid(signedRequest, d, eExp, n),
            ArchetypeKind.QuadrupedMammal => EmitQuadrupedMammal(signedRequest, d, eExp, n),
            ArchetypeKind.ReptileShell    => EmitReptileShell(signedRequest, d, eExp, n),
            ArchetypeKind.Bird            => EmitBird(signedRequest, d, eExp, n),
            ArchetypeKind.PropStatic      => EmitPropStatic(signedRequest, d, eExp, n),
            _ => throw new InvalidOperationException(Reason("archetype-undefined")),
        };
    }

    private static string BlendPath(AssetRequest req) =>
        "./pae-assets/" + req.JobId + "-" + req.Role + ".blend";

    private static string HashHex(string script)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(script);
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    private static EngineEmission Finalize(
        AssetRequest req,
        ArchetypeKind kind,
        string blendPathHint,
        string script,
        string scriptSchema,
        string shapeKeyCatalogSchema,
        int visemeChannels,
        int emotionChannels,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var draft = new AssetManifest(
            RequestHashBlake2b: req.RequestHashBlake2b,
            Archetype: kind,
            Role: req.Role,
            BlendPathHint: blendPathHint,
            EmittedScriptHashBlake2b: HashHex(script),
            ScriptSchema: scriptSchema,
            ShapeKeyCatalogSchema: shapeKeyCatalogSchema,
            VisemeChannelCount: visemeChannels,
            EmotionChannelCount: emotionChannels,
            CreatedUtcIso: req.UtcIso,
            ManifestHashBlake2b: "",
            SignatureHex: "");

        var signed = AssetManifestSigner.Sign(draft, d, eExp, n);
        return new EngineEmission(script, signed);
    }

    private static EngineEmission EmitHumanoid(AssetRequest req, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var proportions = HumanoidProportionsKernel.Derive(req.Seed);
        var path = BlendPath(req);
        var script = HumanoidBmeshEmitter.Emit(proportions, req.Seed, path);
        return Finalize(
            req, ArchetypeKind.Humanoid, path, script,
            HumanoidBmeshEmitter.ScriptSchema,
            HumanoidShapeKeyCatalog.Schema,
            HumanoidShapeKeyCatalog.Visemes.Length,
            HumanoidShapeKeyCatalog.Emotions.Length,
            d, eExp, n);
    }

    private static EngineEmission EmitQuadrupedMammal(AssetRequest req, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var proportions = QuadrupedMammalProportionsKernel.Derive(req.Seed);
        var path = BlendPath(req);
        var script = QuadrupedMammalBmeshEmitter.Emit(proportions, req.Seed, path);
        return Finalize(
            req, ArchetypeKind.QuadrupedMammal, path, script,
            QuadrupedMammalBmeshEmitter.ScriptSchema,
            QuadrupedMammalShapeKeyCatalog.Schema,
            QuadrupedMammalShapeKeyCatalog.Visemes.Length,
            QuadrupedMammalShapeKeyCatalog.Emotions.Length,
            d, eExp, n);
    }

    private static EngineEmission EmitReptileShell(AssetRequest req, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var proportions = ReptileShellProportionsKernel.Derive(req.Seed);
        var path = BlendPath(req);
        var script = ReptileShellBmeshEmitter.Emit(proportions, req.Seed, path);
        return Finalize(
            req, ArchetypeKind.ReptileShell, path, script,
            ReptileShellBmeshEmitter.ScriptSchema,
            ReptileShellShapeKeyCatalog.Schema,
            ReptileShellShapeKeyCatalog.Visemes.Length,
            ReptileShellShapeKeyCatalog.Emotions.Length,
            d, eExp, n);
    }

    private static EngineEmission EmitBird(AssetRequest req, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var proportions = BirdProportionsKernel.Derive(req.Seed);
        var path = BlendPath(req);
        var script = BirdBmeshEmitter.Emit(proportions, req.Seed, path);
        return Finalize(
            req, ArchetypeKind.Bird, path, script,
            BirdBmeshEmitter.ScriptSchema,
            BirdShapeKeyCatalog.Schema,
            BirdShapeKeyCatalog.Visemes.Length,
            BirdShapeKeyCatalog.Emotions.Length,
            d, eExp, n);
    }

    private static EngineEmission EmitPropStatic(AssetRequest req, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var proportions = PropStaticProportionsKernel.Derive(req.Seed);
        var path = BlendPath(req);
        var script = PropStaticBmeshEmitter.Emit(proportions, req.Seed, path);
        // Prop-static has no rig / no shape-keys: channel counts are zero,
        // and the shape-key catalog is the explicit "none" sentinel so
        // downstream consumers can branch deterministically.
        return Finalize(
            req, ArchetypeKind.PropStatic, path, script,
            PropStaticBmeshEmitter.ScriptSchema,
            PropStaticBmeshEmitter.NoShapeKeyCatalogSchema,
            visemeChannels: 0,
            emotionChannels: 0,
            d, eExp, n);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
