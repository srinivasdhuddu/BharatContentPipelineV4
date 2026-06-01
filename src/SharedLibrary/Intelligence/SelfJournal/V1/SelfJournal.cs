// Bharat Cinema OS · E32 — Sense of Self journal.
// Private append-only signed journal of every story made,
// regret/learning/would-do-differently. Owned, not exported.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.SelfJournal.V1;

public sealed record SelfJournalEntry(
    string Schema,
    int EntryIndex,
    long EntryAtMicros,
    string StoryReceiptHashBlake2b,
    string MoodTag,
    string LearnedNote,
    string RegretNote,
    string WouldDoDifferentlyNote,
    string PreviousEntryHashBlake2b,
    string EntryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.self.journal.entry.v1";
}

public sealed record SelfJournalReceipt(
    string Schema,
    string OwnerId,
    ImmutableArray<SelfJournalEntry> Entries,
    string JournalRootHashBlake2b,
    string JournalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.self.journal.v1";
}
