// Bharat Cinema OS · E17.C4 — Canon lookup.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Canon.V1.Corpus;
using SharedLibrary.Intelligence.Canon.V1.Entry;

namespace SharedLibrary.Intelligence.Canon.V1.Lookup;

public static class CanonLookup
{
    public const string Ns = "cinema.canon.lookup";

    public static ImmutableArray<CanonEntry> MatchByArchetype(
        CanonCorpus corpus,
        string archetypeTag,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        if (!CanonCorpusSigner.Verify(corpus, eExp, n))
            throw new InvalidOperationException(Reason("corpus-unsigned"));
        if (string.IsNullOrWhiteSpace(archetypeTag))
            throw new InvalidOperationException(Reason("archetype-tag-empty"));

        return corpus.Entries
            .Where(e => string.Equals(e.ArchetypeTag, archetypeTag, StringComparison.Ordinal))
            .OrderBy(e => e.EntryId, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
