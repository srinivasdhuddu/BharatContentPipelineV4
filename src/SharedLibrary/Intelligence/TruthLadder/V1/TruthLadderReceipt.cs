// Bharat Cinema OS · Tier 2.8 · TruthLadderReceipt.
//
// Signed verdict record. Verdict ∈ {RealCinema, DeclaredSlideshow,
// Refusal}. RefusalReason carries the cinema.truthladder reason-trace
// for the failing rung. Sealed primary-ctor only.

namespace SharedLibrary.Intelligence.TruthLadder.V1;

public sealed record TruthLadderReceipt(
    string Schema,
    string InputHashBlake2b,
    string Verdict,
    string RefusalReason,
    bool   DeclaredSlideshowAccepted,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag           = "cinema.truthladder.verdict.v1";

    public const string VerdictRealCinema        = "real-cinema";
    public const string VerdictDeclaredSlideshow = "declared-slideshow";
    public const string VerdictRefusal           = "refusal";
}
