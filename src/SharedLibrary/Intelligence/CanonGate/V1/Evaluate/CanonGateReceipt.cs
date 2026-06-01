// Bharat Cinema OS · E20.G4 — Canon gate signed receipt.

namespace SharedLibrary.Intelligence.CanonGate.V1.Evaluate;

public sealed record CanonGateReceipt(
    string Schema,
    string RulesHashBlake2b,
    string AssetsHashBlake2b,
    string WatermarkHashBlake2b,
    bool Passed,
    string ViolationsConcatenated,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.gate.canon.receipt.v1";
}
