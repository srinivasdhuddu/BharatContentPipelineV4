// Bharat Cinema OS · Tier 2.3 · PCDU AIM-claim receipt (signed).
//
// Represents ONE of the twelve aim-claims from 19_PCDU_AIM_LEDGER.md.
// Signed individually so any single passing claim is independently
// verifiable; bundled into an AimLedgerBundle for go/no-go gating.
//
// Schema = "rcos.pcdu.aim.claim.v1" — mirrors shipped PCDU `rcos.pcdu.*`
// family verbatim (do NOT rename to cinema.* here; that fork would
// orphan existing PcduNode/Signer/Store conventions).

namespace SharedLibrary.Intelligence.Pcdu.V1;

/// <summary>
/// One AIM-claim receipt. Status ∈ { "pending", "passing", "failing" }.
/// EvidenceReceiptHash binds the claim to its proof artefact (e.g. the
/// Blake2b of a real-render PCDU dump or a kernel-trace receipt). Empty
/// for "pending" claims; required for "passing" / "failing".
/// </summary>
public sealed record AimClaimReceipt(
    string Schema,
    int    ClaimId,
    string Description,
    string FalsifyingGate,
    string Status,
    string EvidenceReceiptHash,
    string ClaimHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pcdu.aim.claim.v1";

    public const string StatusPending = "pending";
    public const string StatusPassing = "passing";
    public const string StatusFailing = "failing";
}
