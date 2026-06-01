// Bharat Cinema OS - Epic L3 - PhonemeAlignmentReceipt.
//
// Signed receipt over a deterministic phoneme onset track produced
// from a signed L2 WavBundleReceipt + the script text being spoken.
// Downstream consumer: CTVE-3 LipsyncTruthGuard.Inspect feeds on
// the Phonemes list directly.
//
// Vow 8: the receipt carries the actual aligned PhonemeOnset list
// so any consumer (LipsyncTruthGuard, future caption / subtitle
// emitter) can audit the data without re-running the aligner.
//
// Reason-trace Ns = "cinema.phoneme.aligner" (defined on the
// PhonemeAligner kernel).

using System.Collections.Generic;
using SharedLibrary.Intelligence.Ctve.V1;

namespace SharedLibrary.Intelligence.Phoneme.V1;

public sealed record PhonemeAlignmentReceipt(
    string Schema,
    string BeatId,
    string NativityAxisTag,
    string BackendKind,
    double AudioDurationMs,
    int PhonemeCount,
    IReadOnlyList<PhonemeOnset> Phonemes,
    string SourceWavBundleHashBlake2b,
    string SourceTextHashBlake2b,
    string PhonemeTrackHashBlake2b,
    string AlignmentHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.phoneme.alignment.v1";

    public const string BackendDeterministicStub = "deterministic-stub";
    public const string BackendLiveAligner = "live-aligner";
}
