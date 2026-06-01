// Bharat Cinema OS · PCDU AIM-claim evidence-binding (signed).
//
// Each binding maps ONE of the twelve AIM claims from
// BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md to its on-disk evidence:
//
//   - SubstrateRelativePath  : repo-relative-forward-slash path to the
//                              substrate file (or signer) that
//                              implements the claim's surface.
//   - FalsifyingGateTestName : the simple-name of the StackDiscipline
//                              lock-gate class that exercises the
//                              falsifying gate for this claim (e.g.
//                              "AssetFactoryLockGate"). Empty when
//                              status is substrate-pending or
//                              stage-2-deferred.
//   - Status                 : substrate-shipped / substrate-pending /
//                              stage-2-deferred. Honesty enum:
//                              shipped iff (a) substrate path exists
//                              AND (b) a falsifying gate exists that
//                              can falsify the claim today.
//
// Charter-mirror shape (NES pattern):
//   canonical JSON -> Blake2b-256 -> textbook RSA modular sign.
// Schema = "rcos.pcdu.aim.evidence.binding.v1".
//
// Reason-trace Ns = "rcos.pcdu.aim.evidence.binding".

namespace SharedLibrary.Intelligence.Pcdu.V1;

public sealed record AimClaimEvidenceBinding(
    string Schema,
    int    ClaimId,
    string ClaimTitle,
    string SubstrateRelativePath,
    string FalsifyingGateTestName,
    string Status,
    string BindingHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pcdu.aim.evidence.binding.v1";

    // shipped       : substrate kernel file exists AND a StackDiscipline
    //                 lock-gate falsifies its charter shape.
    // substrate-only: substrate kernel file exists, no StackDiscipline
    //                 lock-gate yet (gate-name must be empty).
    // stage-2       : neither substrate nor gate; whole claim is
    //                 deferred to Stage-2 (path AND gate empty).
    public const string StatusShipped       = "shipped";
    public const string StatusSubstrateOnly = "substrate-only";
    public const string StatusStage2        = "stage-2";
}
