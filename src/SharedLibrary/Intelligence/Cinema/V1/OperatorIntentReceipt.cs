// Bharat Cinema OS - Phase B substrate. Operator intent receipt (E48).
// Snapshots a human operator's stated intent and binds it to a
// CinemaOsRequest hash. Used downstream to prove the operator
// explicitly elected (e.g.) F0 slideshow vs F1+ real performance.

namespace SharedLibrary.Intelligence.Cinema.V1;

/// <summary>
/// Signed receipt of operator intent. Binds the operator id and an
/// intent slug to a specific CinemaOsRequest by request hash.
/// </summary>
public sealed record OperatorIntentReceipt(
    string JobId,
    string OperatorId,
    string IntentSlug,
    string RequestHashBlake2b,
    OutputFormat ElectedFormat,
    SharedLibrary.Intelligence.NoIllusion.V1.PerformanceContractTag ElectedContract,
    string UtcIso,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.os.intent.v1";
}
