// Bharat Cinema OS - PAE - PaeContractReceipt.
//
// PAE-layer result of the 8 No-Illusion attestations
// (03_OUTPUT_MATRIX.md §1 / E33 / Master Plan v2 §11.2).
//
// PAE owns the four asset-side attestations and computes them
// deterministically from the emitted Python script + AssetManifest:
//
//   act      <- archetype != PropStatic AND script declares an Armature
//   walk     <- act AND archetype is locomotion-capable
//                       (Humanoid / QuadrupedMammal / Bird)
//   react    <- manifest.EmotionChannelCount > 0
//   lipsync  <- manifest.VisemeChannelCount > 0
//
// The four scene-level attestations are bound by hash from a
// signed PaeContractDeclaration and considered present iff
// each declared hash is a non-empty 64-char hex string:
//
//   env-react       <- declaration.EnvReactGuardHashBlake2b
//   camera-intent   <- declaration.CameraIntentPlanHashBlake2b
//   bgm-adaptive    <- declaration.BgmAdaptiveReceiptHashBlake2b
//   vfx-contextual  <- declaration.VfxContextualReceiptHashBlake2b
//
// ContractTag is "real-performance" iff all 8 attestations pass.
// Otherwise the auditor either throws (no quiet downgrade) or, if
// the operator explicitly elected acceptSlideshow=true, emits a
// receipt tagged "slideshow" with Pass=true + FailedAttestation
// set to the first failure (operator-acknowledged downgrade).
//
// Reason-trace Ns = "rcos.contract".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record PaeContractReceipt(
    string Schema,
    string JobId,
    string Role,
    string RequestHashBlake2b,
    string ManifestHashBlake2b,
    string EmittedScriptHashBlake2b,
    string DeclarationHashBlake2b,
    string ContractTag,
    bool AttestActRigged,
    bool AttestWalkRealPose,
    bool AttestReactEmotional,
    bool AttestLipsyncPhoneme,
    bool AttestEnvReact,
    bool AttestCameraIntent,
    bool AttestBgmAdaptive,
    bool AttestVfxContextual,
    string FailedAttestation,
    bool Pass,
    string Reason,
    string UtcIso,
    string AuditHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.contract.receipt.v1";

    public const string TagRealPerformance = "real-performance";
    public const string TagSlideshow       = "slideshow";

    public const string AttestNameAct           = "act";
    public const string AttestNameWalk          = "walk";
    public const string AttestNameReact         = "react";
    public const string AttestNameLipsync       = "lipsync";
    public const string AttestNameEnvReact      = "env-react";
    public const string AttestNameCameraIntent  = "camera-intent";
    public const string AttestNameBgmAdaptive   = "bgm-adaptive";
    public const string AttestNameVfxContextual = "vfx-contextual";
}
