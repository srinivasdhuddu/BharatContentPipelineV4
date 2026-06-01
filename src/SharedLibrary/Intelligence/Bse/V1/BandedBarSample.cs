// Bharat Cinema OS - Phase D5.2 - BandedBarSample (signed PCM bundle).
//
// Signed receipt for one banded-waveguide bar/membrane PCM
// rendering (tabla/mridangam) produced by the deterministic
// banded-waveguide kernel (D5.2). PcmBytesHashBlake2b
// cryptographically pins which bytes were emitted, so the
// (receipt, bytes) pair is byte-replay verifiable across machines
// and against the future C++ STK bridge (D5.3) — STK's `Mridangam`
// + `BandedWG` classes implement the SAME modal-bank math.
//
// Schema tag = "rcos.bse.banded.bar.v1".
// Reason-trace Ns = "rcos.bse.banded.bar".

namespace SharedLibrary.Intelligence.Bse.V1;

public sealed record BandedBarSample(
    string Schema,
    string InstrumentTag,            // "tabla" | "mridangam"
    double FundamentalHz,            // root mode frequency
    double DurationSeconds,
    int    SampleRateHz,
    long   Seed,
    int    ModeCount,                // # of modal partials in preset bank
    int    SampleCount,              // = round(SR * Duration)
    long   PcmByteLength,            // = SampleCount * 2 (16-bit mono LE)
    string PcmBytesHashBlake2b,      // hash of the produced PCM bytes
    string ReceiptHashBlake2b,       // filled by signer (over canonical receipt)
    string SignatureHex)             // filled by signer (RSA)
{
    public const string SchemaTag = "rcos.bse.banded.bar.v1";
}
