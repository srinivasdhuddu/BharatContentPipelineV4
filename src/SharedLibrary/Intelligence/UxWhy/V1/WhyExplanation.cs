// Bharat Cinema OS · E30 — Audience Why-Engine.
// Pause any frame → ask "why?" → plain-language answer citing
// E17 canon + reason-trace.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.UxWhy.V1;

public sealed record WhyExplanation(
    string Schema,
    string FrameReceiptHashBlake2b,
    long FrameAtMicros,
    string CanonCitationHashBlake2b,
    ImmutableArray<string> ReasonTraceNamespaces,
    string ReasonTraceMerkleHashBlake2b,
    string PlainLanguageAnswer,
    string AnswerHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ux.why.answer.v1";
}
