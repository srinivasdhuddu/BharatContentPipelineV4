// Bharat Cinema OS · BE-1..BE-22 coverage manifest (signed master).
//
// Bundles all 22 BeRowBinding entries with summary counts. Mirrors the
// AimClaimEvidenceManifest shape verbatim.
//
// Schema = "rcos.stack.be-coverage.manifest.v1".
//
// Reason-trace Ns = "rcos.stack.be-coverage.manifest".

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Stack.BeCoverage.V1;

public sealed record BeCoverageManifest(
    string Schema,
    IReadOnlyList<BeRowBinding> Rows,
    int    ShippedCount,
    int    PartiallyShippedCount,
    int    LockedCount,
    int    NotStartedCount,
    int    HeldCount,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag      = "rcos.stack.be-coverage.manifest.v1";
    public const int    ExpectedRowCount = 22;
}
