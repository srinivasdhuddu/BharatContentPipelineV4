// Bharat Cinema OS · PCDU AIM-claim evidence-manifest (signed master).
//
// Bundles all twelve AimClaimEvidenceBindings into a single signed
// master manifest. Mirrors AimLedgerBundle convention: per-binding
// signing + master-bundle signing, so a tamper at any layer breaks
// verification end-to-end.
//
// Schema = "rcos.pcdu.aim.evidence.manifest.v1".
//
// Reason-trace Ns = "rcos.pcdu.aim.evidence.manifest".

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Pcdu.V1;

public sealed record AimClaimEvidenceManifest(
    string Schema,
    IReadOnlyList<AimClaimEvidenceBinding> Bindings,
    int    SubstrateShippedCount,
    int    SubstratePendingCount,
    int    Stage2DeferredCount,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag        = "rcos.pcdu.aim.evidence.manifest.v1";
    public const int    ExpectedBindingCount = 12;
}
