// Bharat Cinema OS · E18.G3 — Grammar book aggregate.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;

public sealed record GrammarBook(
    string Schema,
    ImmutableArray<GrammarRule> Rules,
    string BookHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cinema.grammar.book.v1";
}
