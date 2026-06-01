// Bharat Cinema OS · E10.M3 — Matrix cell receipt.

namespace SharedLibrary.Intelligence.Matrix221.V1.Receipt;

public sealed record MatrixCellReceipt(
    string Schema,
    string CellHashBlake2b,
    string OutputBytesHashBlake2b,
    bool SelfCertPass,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.matrix.221.receipt.v1";
}
