// Bharat Cinema OS - Phase D. Harmonic engine receipt.
// Chord progression + mode + key-shift + dissonance derived from
// the ENS tensor + signed motif + signed plan. Reason-trace
// cinema.music.harmonic.

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public sealed record HarmonicEngineReceipt(
    string Schema,
    string JobId,
    string ModeName,
    string ChordProgressionCsv,
    int KeyShiftSemitones,
    double Dissonance,
    string SourceMotifHashBlake2b,
    string SourceTensorHashBlake2b,
    string SourcePlanHashBlake2b,
    string SourceRequestHashBlake2b,
    string HarmonicHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.harmonic.v1";
}
