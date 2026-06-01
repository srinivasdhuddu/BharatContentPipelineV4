// Bharat Cinema OS · Movie V2 composition (full-pillar fold — additive over V1).
//
// Binds the remaining Cinema-OS substrates V1 did not carry:
//   - CMS rig-curve receipts          (E35)
//   - MEI environment receipts        (E36)
//   - CMR world-memory ledger receipt (E39)
//   - ERM render receipts             (E41)
//   - SML pose-projection receipts    (E42)

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Movie.V2;

public sealed record MovieCompositionV2(
    string                Schema,
    string                MovieId,
    string                V1CompositionHashHex,
    IReadOnlyList<string> CmsRigCurveHashes,
    IReadOnlyList<string> MeiEnvironmentHashes,
    string                CmrWorldMemoryLedgerHashHex,
    IReadOnlyList<string> ErmRenderHashes,
    IReadOnlyList<string> SmlPoseProjectionHashes,
    IReadOnlyList<string> ReasonTrace,
    string                CompositionV2HashBlake2bHex,
    string                SignatureHex)
{
    public const string SchemaTag           = "cinema.movie.composition.v2";
    public const int    MinReasonTraceCount = 6;
    public const int    HashHexBytes        = 64;
}
