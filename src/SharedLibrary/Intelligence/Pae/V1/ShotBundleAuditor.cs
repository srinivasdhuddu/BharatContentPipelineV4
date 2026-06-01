// Bharat Cinema OS - PAE - ShotBundleAuditor §3.6.
//
// Top-level shot-level cross-bind auditor. Takes the three signed
// receipts that together describe one shot's procedural state and
// refuses unless their hash-references form a closed graph:
//
//   (1) Verify every AssetManifest signature.
//   (2) Verify the MaterialBinding signature.
//   (3) Verify the SceneSpec signature.
//   (4) scene.MaterialBindingHashBlake2b == binding.BindingHashBlake2b
//   (5) binding.RequestHashBlake2b appears among manifest request hashes
//       (the focal character whose look is governed by the binding).
//   (6) Every CharacterPlacement.AssetRequestHashBlake2b in the scene
//       is backed by exactly one signed manifest.
//
// On success, signs and returns a ShotBundleReceipt. On any cross-
// bind failure, throws with reason-trace (no silent downgrade — the
// charter forbids it).
//
// This auditor is complementary to PaeContractAuditor: that one
// proves the 8 No-Illusion attestations for ONE character given its
// declaration; this one proves that the per-shot procedural graph
// of N characters + 1 binding + 1 scene is internally consistent
// before the runner emits a single byte of bpy.
//
// Pure-static, deterministic, no I/O.
//
// Reason-trace Ns = "rcos.shot".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

public static class ShotBundleAuditor
{
    public const string Ns = "rcos.shot";

    public static ShotBundleReceipt Audit(
        IReadOnlyList<AssetManifest> signedManifests,
        MaterialBinding signedBinding,
        SceneSpec signedScene,
        string jobId,
        string utcIso,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedManifests);
        ArgumentNullException.ThrowIfNull(signedBinding);
        ArgumentNullException.ThrowIfNull(signedScene);

        if (signedManifests.Count == 0)
            throw new InvalidOperationException(Reason("manifests-empty"));
        if (string.IsNullOrWhiteSpace(jobId))
            throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(utcIso))
            throw new InvalidOperationException(Reason("utc-empty"));

        // ---- (1) manifests ----
        for (int i = 0; i < signedManifests.Count; i++)
        {
            var m = signedManifests[i];
            if (m is null)
                throw new InvalidOperationException(
                    Reason($"manifest-null|index={i}"));
            if (!AssetManifestSigner.Verify(m, eExp, n))
                throw new InvalidOperationException(
                    Reason($"manifest-unverified|index={i}"));
        }

        // ---- (2) binding ----
        if (!MaterialBindingSigner.Verify(signedBinding, eExp, n))
            throw new InvalidOperationException(Reason("binding-unverified"));

        // ---- (3) scene ----
        if (!SceneComposer.Verify(signedScene, eExp, n))
            throw new InvalidOperationException(Reason("scene-unverified"));

        // ---- (4) scene -> binding hash linkage ----
        if (!string.Equals(
                signedScene.MaterialBindingHashBlake2b,
                signedBinding.BindingHashBlake2b,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                Reason($"scene-binding-mismatch|scene={signedScene.MaterialBindingHashBlake2b}|binding={signedBinding.BindingHashBlake2b}"));

        // ---- (5) binding -> manifest linkage (focal character) ----
        var manifestRequestHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < signedManifests.Count; i++)
            manifestRequestHashes.Add(signedManifests[i].RequestHashBlake2b);

        if (!manifestRequestHashes.Contains(signedBinding.RequestHashBlake2b))
            throw new InvalidOperationException(
                Reason($"binding-asset-orphan|request={signedBinding.RequestHashBlake2b}"));

        // ---- (6) scene characters -> manifests linkage ----
        if (signedScene.Characters is null || signedScene.Characters.Count == 0)
            throw new InvalidOperationException(Reason("scene-characters-empty"));

        for (int i = 0; i < signedScene.Characters.Count; i++)
        {
            var c = signedScene.Characters[i];
            if (!manifestRequestHashes.Contains(c.AssetRequestHashBlake2b))
                throw new InvalidOperationException(
                    Reason($"scene-character-orphan|role={c.Role}|request={c.AssetRequestHashBlake2b}"));
        }

        var draft = new ShotBundleReceipt(
            Schema: ShotBundleReceipt.SchemaTag,
            JobId: jobId,
            ShotId: signedScene.ShotId,
            PlanHashBlake2b: signedScene.PlanHashBlake2b,
            SceneHashBlake2b: signedScene.SceneHashBlake2b,
            MaterialBindingHashBlake2b: signedBinding.BindingHashBlake2b,
            FocalAssetRequestHashBlake2b: signedBinding.RequestHashBlake2b,
            ManifestCount: signedManifests.Count,
            CharacterCount: signedScene.Characters.Count,
            Pass: true,
            Reason: Reason($"closed-graph|job={jobId}|shot={signedScene.ShotId}|manifests={signedManifests.Count}|characters={signedScene.Characters.Count}"),
            CreatedUtcIso: utcIso,
            BundleHashBlake2b: "",
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    public static ShotBundleReceipt Sign(ShotBundleReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ShotBundleReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(
                Convert.ToHexString(hash.Digest),
                r.BundleHashBlake2b,
                StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse(
                "0" + r.SignatureHex,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalJson(ShotBundleReceipt r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    private static string Reason(string detail) => $"{Ns}|refused|reason={detail}";
}
