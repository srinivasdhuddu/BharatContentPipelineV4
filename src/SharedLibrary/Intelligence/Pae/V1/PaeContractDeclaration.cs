// Bharat Cinema OS - PAE - PaeContractDeclaration.
//
// Operator-supplied pre-render attestation that binds the four
// scene-level No-Illusion attestations whose evidence does NOT
// live inside the PAE asset itself:
//
//   env-react       <- Environment guard receipt (wind/fog/light/etc.)
//   camera-intent   <- DCA-authored UPC plan camera path
//   bgm-adaptive    <- ESP signed BGM receipt
//   vfx-contextual  <- RVI signed VFX receipt
//
// The operator declares the Blake2b-256 hash of each of those
// signed upstream guards / plans / receipts; the PaeContractAuditor
// binds them into its signed receipt without ever interpreting
// them. That keeps the auditor honest about WHERE evidence lives:
// PAE owns act / walk / react / lipsync (provable from the
// emitted Python script + AssetManifest); the other four are
// scene-graph evidence and are bound only by hash.
//
// ExpectedRequestHashBlake2b cross-binds the declaration to a
// specific AssetRequest; the auditor refuses to accept a
// declaration that doesn't match the manifest it was given.
//
// Reason-trace Ns = "rcos.contract".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record PaeContractDeclaration(
    string JobId,
    string Role,
    string ExpectedRequestHashBlake2b,
    string EnvReactGuardHashBlake2b,
    string CameraIntentPlanHashBlake2b,
    string BgmAdaptiveReceiptHashBlake2b,
    string VfxContextualReceiptHashBlake2b,
    string UtcIso,
    string DeclarationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.contract.declaration.v1";
}
