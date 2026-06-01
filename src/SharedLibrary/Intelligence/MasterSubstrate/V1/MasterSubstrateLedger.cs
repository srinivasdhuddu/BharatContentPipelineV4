// Bharat Cinema OS · Master substrate ledger (signed receipt-of-receipts).
//
// Single signed verdict that pins ALL the major child substrate
// manifests at once. Any tamper of any child manifest, OR any
// removal/reordering of entries, breaks this master signature.
//
// Schema = "rcos.master.substrate.ledger.v1".
//
// Reason-trace Ns = "rcos.master.substrate.ledger".

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.MasterSubstrate.V1;

public sealed record MasterSubstrateLedger(
    string Schema,
    IReadOnlyList<MasterSubstrateEntry> Entries,
    int    EntryCount,
    string MasterHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag         = "rcos.master.substrate.ledger.v1";
    public const int    ExpectedEntryCount = 5;
}
