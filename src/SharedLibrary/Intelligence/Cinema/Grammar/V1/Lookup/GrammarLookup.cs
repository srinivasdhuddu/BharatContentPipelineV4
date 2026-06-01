// Bharat Cinema OS · E18.G4 — Grammar lookup by beat.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Lookup;

public static class GrammarLookup
{
    public const string Ns = "cinema.cinema.grammar.lookup";

    public static ImmutableArray<GrammarRule> MatchByBeat(GrammarBook book, string beatTag, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(book);
        if (!GrammarBookSigner.Verify(book, eExp, n))
            throw new InvalidOperationException(Reason("book-unsigned"));
        if (string.IsNullOrWhiteSpace(beatTag))
            throw new InvalidOperationException(Reason("beat-tag-empty"));
        return book.Rules
            .Where(r => string.Equals(r.BeatTag, beatTag, StringComparison.Ordinal))
            .OrderBy(r => r.RuleId, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
