// Bharat Cinema OS · E17.C1 — Canon entry v1.

namespace SharedLibrary.Intelligence.Canon.V1.Entry;

public sealed record CanonEntry(
    string Schema,
    string EntryId,
    string Tradition,
    string ArchetypeTag,
    long ToneMicro,
    string EntryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.canon.entry.v1";
}
