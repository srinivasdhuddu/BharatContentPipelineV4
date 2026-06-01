// Bharat Cinema OS · Tier 2.9 · FilmBundle.
//
// Five-receipt parent bundle. Receipts MUST be ordered by
// StageOrdinal 1..5 with prev-hash linkage validated. CumulativeUsd
// is the sum of per-stage AmountMicroUsd. Sealed primary-ctor only.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Cost.ReceiptChain.V1;

public sealed record FilmBundle(
    string Schema,
    string JobId,
    IReadOnlyList<ChainedStageReceipt> Receipts,
    long   CumulativeMicroUsd,
    string ChainHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cost.receipt-chain.bundle.v1";
}
