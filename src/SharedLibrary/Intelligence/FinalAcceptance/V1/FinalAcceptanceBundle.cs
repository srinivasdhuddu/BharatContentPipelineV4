// Bharat Cinema OS · E27 — Final 221-Receipt Acceptance + Launch.
// Single signed bundle: 221 receipts, every gate green, end-to-end
// provenance verifiable, replay theatre proven, addictive surface
// live, journal entry written.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.FinalAcceptance.V1;

public sealed record FinalAcceptanceBundle(
    string Schema,
    int TotalReceipts,
    ImmutableArray<string> ReceiptHashesBlake2b,
    string ReceiptsMerkleHashBlake2b,
    string PillarsAttestationHashBlake2b,
    string ReplayPublicationHashBlake2b,
    string CreatorTimelineHashBlake2b,
    string SelfJournalEntryHashBlake2b,
    long AcceptedAtMicros,
    bool AllGatesGreen,
    string AcceptanceHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.final.221.v1";
    public const int CharterReceiptCount = 221;
}
