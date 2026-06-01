// Bharat Cinema OS - PAE - PaeContractAuditor.
//
// The PAE-layer enforcer of the 8 No-Illusion attestations
// (03_OUTPUT_MATRIX.md §1 / 13_PROCEDURAL_ASSET_NOTE.md §3.5).
// Pure-static, deterministic, no I/O.
//
// Audit(manifest, pythonScript, signedDeclaration, d, e, n,
//       jobId, utcIso, acceptSlideshow=false):
//   (1) Verify AssetManifest signature.
//   (2) Recompute Blake2b-256 of pythonScript; refuse if it does
//       not match manifest.EmittedScriptHashBlake2b (tamper).
//   (3) Verify the signed PaeContractDeclaration.
//   (4) Cross-bind: declaration.ExpectedRequestHashBlake2b must
//       equal manifest.RequestHashBlake2b; declaration.Role must
//       equal manifest.Role; declaration.JobId must equal jobId.
//   (5) Compute the 4 asset-side attestations deterministically:
//         act     = archetype != PropStatic AND script declares Armature
//         walk    = act AND archetype in {Humanoid, Quadruped, Bird}
//         react   = manifest.EmotionChannelCount > 0
//         lipsync = manifest.VisemeChannelCount > 0
//   (6) Compute the 4 scene-side attestations from declaration:
//         env-react / camera-intent / bgm-adaptive / vfx-contextual
//         each pass iff their declared hash is a non-empty 64-char hex.
//   (7) Pass = all 8 true. On any false:
//         * acceptSlideshow == false  -> throw with reason-trace.
//         * acceptSlideshow == true   -> sign a "forced-slideshow"
//             receipt with Pass=true + FailedAttestation set
//             (operator explicitly accepted the downgrade).
//   (8) Sign and return the receipt.
//
// PropStatic is the only archetype that cannot satisfy the
// real-performance contract on its own (no rig, no shape-keys).
// Calling Audit on a PropStatic manifest without acceptSlideshow
// fails on the "act" attestation; with acceptSlideshow=true it
// emits a slideshow receipt (the F0 path).
//
// Reason-trace Ns = "rcos.contract".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

public static class PaeContractAuditor
{
    public const string Ns = "rcos.contract";

    public static PaeContractReceipt Audit(
        AssetManifest manifest,
        string pythonScript,
        PaeContractDeclaration signedDeclaration,
        string jobId,
        string utcIso,
        BigInteger d,
        BigInteger eExp,
        BigInteger n,
        bool acceptSlideshow = false)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(signedDeclaration);
        if (pythonScript is null) throw new InvalidOperationException(Reason("script-null"));
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(utcIso)) throw new InvalidOperationException(Reason("utc-empty"));

        if (!AssetManifestSigner.Verify(manifest, eExp, n))
            throw new InvalidOperationException(Reason("manifest-unverified"));

        var scriptBytes = System.Text.Encoding.UTF8.GetBytes(pythonScript);
        var scriptHashHex = Convert.ToHexString(Blake2bHash.Hash(scriptBytes, 32).Digest);
        if (!string.Equals(scriptHashHex, manifest.EmittedScriptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("script-hash-mismatch"));

        if (!PaeContractDeclarationSigner.Verify(signedDeclaration, eExp, n))
            throw new InvalidOperationException(Reason("declaration-unverified"));

        if (!string.Equals(signedDeclaration.JobId, jobId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("declaration-job-id-mismatch"));
        if (!string.Equals(signedDeclaration.Role, manifest.Role, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("declaration-role-mismatch"));
        if (!string.Equals(signedDeclaration.ExpectedRequestHashBlake2b, manifest.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("declaration-request-hash-mismatch"));

        // ----- (5) asset-side attestations -----
        bool act = manifest.Archetype != ArchetypeKind.PropStatic
                   && pythonScript.IndexOf("Armature", StringComparison.Ordinal) >= 0;
        bool walk = act
                    && (manifest.Archetype == ArchetypeKind.Humanoid
                        || manifest.Archetype == ArchetypeKind.QuadrupedMammal
                        || manifest.Archetype == ArchetypeKind.Bird);
        bool react = manifest.EmotionChannelCount > 0;
        bool lipsync = manifest.VisemeChannelCount > 0;

        // ----- (6) scene-side attestations bound by declared hashes -----
        bool envReact      = IsBlake2b256Hex(signedDeclaration.EnvReactGuardHashBlake2b);
        bool cameraIntent  = IsBlake2b256Hex(signedDeclaration.CameraIntentPlanHashBlake2b);
        bool bgmAdaptive   = IsBlake2b256Hex(signedDeclaration.BgmAdaptiveReceiptHashBlake2b);
        bool vfxContextual = IsBlake2b256Hex(signedDeclaration.VfxContextualReceiptHashBlake2b);

        string failed = FirstFailed(
            (PaeContractReceipt.AttestNameAct,           act),
            (PaeContractReceipt.AttestNameWalk,          walk),
            (PaeContractReceipt.AttestNameReact,         react),
            (PaeContractReceipt.AttestNameLipsync,       lipsync),
            (PaeContractReceipt.AttestNameEnvReact,      envReact),
            (PaeContractReceipt.AttestNameCameraIntent,  cameraIntent),
            (PaeContractReceipt.AttestNameBgmAdaptive,   bgmAdaptive),
            (PaeContractReceipt.AttestNameVfxContextual, vfxContextual));

        bool allPass = failed.Length == 0;

        if (!allPass && !acceptSlideshow)
            throw new InvalidOperationException(Reason($"attestation-false|attestation={failed}"));

        string contractTag = allPass
            ? PaeContractReceipt.TagRealPerformance
            : PaeContractReceipt.TagSlideshow;
        string reasonOut = allPass
            ? Reason($"real-performance|job={jobId}|role={manifest.Role}")
            : Reason($"forced-slideshow|operator-accepted|failed={failed}");

        var draft = new PaeContractReceipt(
            Schema: PaeContractReceipt.SchemaTag,
            JobId: jobId,
            Role: manifest.Role,
            RequestHashBlake2b: manifest.RequestHashBlake2b,
            ManifestHashBlake2b: manifest.ManifestHashBlake2b,
            EmittedScriptHashBlake2b: manifest.EmittedScriptHashBlake2b,
            DeclarationHashBlake2b: signedDeclaration.DeclarationHashBlake2b,
            ContractTag: contractTag,
            AttestActRigged: act,
            AttestWalkRealPose: walk,
            AttestReactEmotional: react,
            AttestLipsyncPhoneme: lipsync,
            AttestEnvReact: envReact,
            AttestCameraIntent: cameraIntent,
            AttestBgmAdaptive: bgmAdaptive,
            AttestVfxContextual: vfxContextual,
            FailedAttestation: failed,
            Pass: true,
            Reason: reasonOut,
            UtcIso: utcIso,
            AuditHashBlake2b: "",
            SignatureHex: "");

        return PaeContractReceiptSigner.Sign(draft, d, eExp, n);
    }

    private static bool IsBlake2b256Hex(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        if (s.Length != 64) return false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!ok) return false;
        }
        return true;
    }

    private static string FirstFailed(params (string name, bool pass)[] attestations)
    {
        foreach (var (name, pass) in attestations)
            if (!pass) return name;
        return "";
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
