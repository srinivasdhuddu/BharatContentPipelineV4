// Bharat Cinema OS - Phase D. Adaptive music motif receipt.
// Symbolic motif (root pitch + scale + interval sequence + tempo)
// emerges deterministically from the signed request + ENS tensor +
// archetype. Reason-trace cinema.music.motif.

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public sealed record MotifEngineReceipt(
    string Schema,
    string JobId,
    string EmbodimentId,
    string Archetype,
    int Seed,
    int RootMidi,
    string ScaleName,
    string IntervalsCsv,
    double TempoBpm,
    string SourceTensorHashBlake2b,
    string SourceRequestHashBlake2b,
    string MotifHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.motif.v1";
}
