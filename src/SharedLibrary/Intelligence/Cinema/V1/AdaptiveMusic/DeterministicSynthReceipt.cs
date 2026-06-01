// Bharat Cinema OS - Phase D. Deterministic synth receipt.
// Witnesses an int16 PCM buffer rendered from the signed motif +
// orchestration. Real FluidSynth / JUCE / SuperCollider wire lives
// in the Phase A executor leg; here we ship a pure-CLR
// sine-summation backend so the audio-bytes-deterministic-on-replay
// gate (Phase D DoD section 5) can be enforced today.
// Reason-trace cinema.music.synth.

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public sealed record DeterministicSynthReceipt(
    string Schema,
    string JobId,
    int SampleRateHz,
    int SampleCount,
    string PcmBytesHashBlake2b,
    string SourceMotifHashBlake2b,
    string SourceOrchestrationHashBlake2b,
    string SourceRequestHashBlake2b,
    string SynthReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.synth.v1";
}
