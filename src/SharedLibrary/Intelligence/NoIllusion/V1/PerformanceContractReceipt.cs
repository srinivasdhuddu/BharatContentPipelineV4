// Bharat Cinema OS - Epic L1 - PerformanceContractReceipt.
//
// E33 / Master Plan v2 §11.2: the No-Illusion Performance Contract
// AUDITOR result. Eight signed truth attestations, each computed
// from an actually-signed upstream receipt - never operator-asserted:
//
//   act              <- signed CMS rig-curve receipt verified
//   walk             <- signed CMS receipt + non-trivial biomechanics
//   react            <- signed ENS tensor verified + non-zero axes
//   lipsync          <- signed LipsyncTruthGuard Pass + verified
//   env-react        <- signed EnvironmentReactivityGuard Pass + verified
//   camera-intent    <- signed UPC plan CameraPathHash non-empty + verified
//   bgm-adaptive     <- signed ESP BGM receipt verified + axes non-zero
//   vfx-contextual   <- signed RVI VFX receipt verified + axes non-zero
//
// Per Master Plan v2 §11.2: "Failing any attestation = output is
// rejected at the PerformanceContractAuditor stage and is forced to
// declare itself F0-Slideshow (intentional illusion) instead.
// There is no quiet downgrade." Auditor enforces that contract.

namespace SharedLibrary.Intelligence.NoIllusion.V1;

public sealed record PerformanceContractReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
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
    string DeclarationHashBlake2b,
    string CmsRigCurveHashBlake2b,
    string EnsTensorHashBlake2b,
    string LipsyncGuardHashBlake2b,
    string EnvironmentGuardHashBlake2b,
    string UpcPlanHashBlake2b,
    string EspBgmHashBlake2b,
    string RviVfxHashBlake2b,
    string AuditHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.contract.audit.v1";

    public const string AttestNameAct = "act";
    public const string AttestNameWalk = "walk";
    public const string AttestNameReact = "react";
    public const string AttestNameLipsync = "lipsync";
    public const string AttestNameEnvReact = "env-react";
    public const string AttestNameCameraIntent = "camera-intent";
    public const string AttestNameBgmAdaptive = "bgm-adaptive";
    public const string AttestNameVfxContextual = "vfx-contextual";

    public const string TagRealPerformance = "real-performance";
    public const string TagSlideshow = "slideshow";
}
