// Bharat Cinema OS · N6 sub-step N6.3 · BseScoreBundle + BseScoreEvent.
//
// Signed deterministic score bundle. Carries the score as a
// canonical CSV string (`tickMilli:semitone:role:durMilli`
// joined by `;`, sorted by tickMilli ASC, then role ASC, then
// semitone ASC) so the entire bundle hashes cleanly.
//
// Charter Rule 13: no pixel/video/frame substrings on properties.

namespace SharedLibrary.Intelligence.Bse.V1.Conductor;

public sealed record BseScoreBundle(
    string Schema,
    string SceneNodeId,
    string TasteHashBlake2b,
    string AttentionHashBlake2b,
    string BeatsHashBlake2b,
    string GrammarHashBlake2b,
    long   Seed,
    string DominantRasa,
    string RagaUsed,
    string TalaUsed,
    int    TempoBpm,
    string ScoreEventsCanonicalCsv,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bse.score.v1";
}

public sealed record BseScoreEvent(
    int    StartTickMilli,
    int    Semitone,
    string Role,
    int    DurationMilli);
