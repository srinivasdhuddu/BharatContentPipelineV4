// Bharat Cinema OS - Phase D5.4 - BseScoreMix (signed stem-mix bundle).
//
// Signed receipt for one BSE multi-instrument render produced by
// the deterministic BSE score orchestrator (D5.4) — raga melody on
// the D5.1 KarplusStrong string + tala drum on the D5.2 banded
// waveguide membrane → per-stem PCM hashes + summed-and-normalised
// final mix PCM hash. PcmBytesHashBlake2b cryptographically pins
// the mixdown bytes; the per-stem hashes pin the inputs.
//
// Schema tag = "rcos.bse.score.mix.v1".
// Reason-trace Ns = "rcos.bse.score.mix".

namespace SharedLibrary.Intelligence.Bse.V1;

public sealed record BseScoreMix(
    string Schema,
    string RagaTag,
    string TalaTag,
    double TempoBpm,
    double DurationSeconds,
    int    SampleRateHz,
    long   Seed,
    int    NoteCount,                 // # of melody notes emitted
    int    BeatCount,                 // # of drum strikes emitted
    int    SampleCount,                // = round(SR * Duration)
    long   PcmByteLength,              // = SampleCount * 2 (16-bit mono LE)
    string MelodyStemHashBlake2b,      // hash of melody-only PCM
    string DrumStemHashBlake2b,        // hash of drum-only   PCM
    string PcmBytesHashBlake2b,        // hash of final mixed PCM
    string ReceiptHashBlake2b,         // filled by signer (over canonical receipt)
    string SignatureHex)               // filled by signer (RSA)
{
    public const string SchemaTag = "rcos.bse.score.mix.v1";
}
