// Bharat Cinema OS - Phase D5.1 - WaveguideStringSample (signed PCM bundle).
//
// Signed receipt for one plucked-string PCM rendering produced by
// the deterministic Karplus-Strong digital-waveguide kernel
// (D5.1). The PCM bytes themselves flow alongside the receipt;
// PcmBytesHashBlake2b in the receipt cryptographically pins which
// bytes were emitted, so the (receipt, bytes) pair is byte-replay
// verifiable across machines and across the future C++ STK bridge
// (D5.3) — the real STK `Plucked` class implements the SAME math.
//
// Schema tag = "rcos.bse.waveguide.string.v1".
// Reason-trace Ns = "rcos.bse.waveguide.string".

namespace SharedLibrary.Intelligence.Bse.V1;

public sealed record WaveguideStringSample(
    string Schema,
    string InstrumentTag,            // e.g. "sitar", "veena", "tanpura"
    double FundamentalHz,
    double DurationSeconds,
    int    SampleRateHz,
    double DecayPerSample,           // typical 0.996..0.9998
    long   Seed,
    int    SampleCount,              // = round(SR * Duration)
    long   PcmByteLength,            // = SampleCount * 2 (16-bit mono LE)
    string PcmBytesHashBlake2b,      // hash of the produced PCM bytes
    string ReceiptHashBlake2b,       // filled by signer (over canonical receipt)
    string SignatureHex)             // filled by signer (RSA)
{
    public const string SchemaTag = "rcos.bse.waveguide.string.v1";
}
