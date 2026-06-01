// Bharat Cinema OS - Phase D. Orchestration engine receipt.
// Stem-mix gains (ambient / percussion / melody / tension) and
// silence ratio derived from the ENS tensor; cross-bound to
// motif + harmonic + plan + request. Reason-trace
// cinema.music.orchestration.

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public sealed record OrchestrationEngineReceipt(
    string Schema,
    string JobId,
    double AmbientGain,
    double PercussionGain,
    double MelodyGain,
    double TensionStemGain,
    double SilenceRatio,
    string SourceMotifHashBlake2b,
    string SourceHarmonicHashBlake2b,
    string SourceTensorHashBlake2b,
    string SourceRequestHashBlake2b,
    string OrchestrationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.orchestration.v1";
}
