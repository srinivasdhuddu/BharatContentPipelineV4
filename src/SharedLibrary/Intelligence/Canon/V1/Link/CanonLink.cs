// Bharat Cinema OS · E17.C2 — Canon link v1.

namespace SharedLibrary.Intelligence.Canon.V1.Link;

public sealed record CanonLink(
    string Schema,
    string FromEntryId,
    string ToEntryId,
    string RelationTag,
    long AffinityMicro,
    string LinkHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.canon.link.v1";
}
