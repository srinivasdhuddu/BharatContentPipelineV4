// Bharat Cinema OS · N6 sub-step N6.1 · RasaRagaGrammar.
//
// AIM §17 Bharat Score Engine (BSE). Signed, brother-locked
// canonical rasa→raga grammar. v0 covers the 8 N5-canonical rasa
// axes (no `vira` — kept aligned with AadTasteVector.RasaAxes so
// AAD output can feed BSE without an axis-set mismatch).
//
// Charter Rule 13: no pixel/video/frame substrings on properties.

namespace SharedLibrary.Intelligence.Bse.V1.Conductor;

public sealed record RasaRagaGrammar(
    string Schema,
    string GrammarBodyJson,
    string GrammarHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bse.grammar.v1";
}
