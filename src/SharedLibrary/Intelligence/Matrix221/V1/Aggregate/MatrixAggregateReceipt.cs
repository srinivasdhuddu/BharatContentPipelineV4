// Bharat Cinema OS · E10.M5 — Matrix aggregate receipt.

namespace SharedLibrary.Intelligence.Matrix221.V1.Aggregate;

public sealed record MatrixAggregateReceipt(
    string Schema,
    string BundleHashBlake2b,
    string ReceiptsMerkleHashBlake2b,
    int CellCount,
    bool AllSelfCertPass,
    string AggregateHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.matrix.221.aggregate.v1";
}
