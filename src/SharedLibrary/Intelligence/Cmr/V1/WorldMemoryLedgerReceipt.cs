// Bharat Cinema OS - Epic H1. World-memory ledger receipt.
// Signed Merkle chain across beats. Each entry binds
// (BeatId, PrevLedgerHash, ResidueHashBlake2b) and emits an
// EntryHashBlake2b = Blake2b("cmr.world-memory|"+beat+"|"+
// prev+"|"+residue). The receipt's HeadEntryHash is the latest
// entry hash; this is the value MEI (G2) and ERM (G5a) consume
// as worldMemoryHash. Empty ledgers carry HeadEntryHash =
// "0"*64 (genesis sentinel). The receipt itself signs over its
// full entry sequence so any tampering breaks verification.
// Retires substitution debt D7 (no cross-beat memory).

namespace SharedLibrary.Intelligence.Cmr.V1;

/// <summary>
/// One immutable entry in the world-memory Merkle chain.
/// <see cref="EntryHashBlake2b"/> = Blake2b-256 of the canonical
/// concatenation of BeatId, PrevLedgerHash, and
/// ResidueHashBlake2b (UTF-8 with "|" delimiters).
/// </summary>
public sealed record WorldMemoryEntry(
    string BeatId,
    string PrevLedgerHash,
    string ResidueHashBlake2b,
    string EntryHashBlake2b);

public sealed record WorldMemoryLedgerReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    System.Collections.Generic.IReadOnlyList<WorldMemoryEntry> Entries,
    string HeadEntryHash,
    string LedgerHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cmr.world-memory.v1";
    public const string GenesisHead = "0000000000000000000000000000000000000000000000000000000000000000";
}
