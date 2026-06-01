// Bharat Cinema OS · E17.C3 — Canon corpus v1.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Canon.V1.Entry;
using SharedLibrary.Intelligence.Canon.V1.Link;

namespace SharedLibrary.Intelligence.Canon.V1.Corpus;

public sealed record CanonCorpus(
    string Schema,
    ImmutableArray<CanonEntry> Entries,
    ImmutableArray<CanonLink> Links,
    string CorpusHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.canon.corpus.v1";
}
