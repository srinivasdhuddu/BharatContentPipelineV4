// Bharat Cinema OS · Master substrate ledger entry (signed).
//
// One entry per child signed manifest in the Cinema-OS substrate
// (AimLedger, AimClaimEvidenceManifest, BeCoverageManifest,
// MemoryCoverageReceipt). Each entry pins the child's schema tag,
// its Blake2b master-hash, and its RSA signature, so that any
// downstream tamper of ANY child is detectable from the master
// ledger alone.
//
// Schema = "rcos.master.substrate.entry.v1".
//
// Reason-trace Ns = "rcos.master.substrate.entry".

namespace SharedLibrary.Intelligence.MasterSubstrate.V1;

public sealed record MasterSubstrateEntry(
    string Schema,
    int    OrderIndex,             // 1..N strict ascending
    string ChildManifestName,      // e.g. "AimLedgerBundle"
    string ChildSchemaTag,         // e.g. "rcos.pcdu.aim.ledger.v1"
    string ChildMasterHashBlake2b, // hex
    string ChildSignatureHex,
    string EntryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.master.substrate.entry.v1";
}
