// Bharat Cinema OS · E40 — Performance Language Engine (PLE).
// Per-nativity-lane signed grammar packet covering gesture rhythm,
// eye-contact norms, silence behaviour, devotional intensity,
// cinematic timing. Adapts the performance itself, not the dub.

namespace SharedLibrary.Intelligence.Ple.V1;

public sealed record PleGrammarPacket(
    string Schema,
    string NativityAxisTag,
    double GestureRhythm,
    double EyeContactNorm,
    double SilenceBehaviour,
    double DevotionalIntensity,
    double CinematicTiming,
    string PacketHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ple.grammar.v1";
}
