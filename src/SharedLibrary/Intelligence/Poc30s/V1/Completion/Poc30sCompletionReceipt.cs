// Bharat Cinema OS · Tier 2.21 · Poc30s completion receipt.
//
// Additive substrate finisher on top of existing `Poc30sReceipt`
// (Stage-1 11-fact gate stays untouched per Law 15). Pins:
//   • duration window 30.0..30.5s (POC reproducibility)
//   • render-cost ceilings (wallclock ≤ 30min, GPU-sec ≤ 50hrs,
//     VRAM ≤ 8GB) — falsifies the ₹7,500 / 30-min Film-One economic
//     claim per BharatCinemaOSAIM/15_FILM_ONE_LOCK.md
//   • all five innovation axes witnessed
//   • brother verdict not Pending
//   • ContentId = Blake2b-256(perfPlanHash || frameBundleHash ||
//     bgmHash || voiceHash || fps || durationSeconds)

namespace SharedLibrary.Intelligence.Poc30s.V1.Completion;

public sealed record Poc30sCompletionReceipt(
    string Schema,
    string PocId,
    string SourceReceiptHashBlake2b,
    int    DurationSeconds,
    int    Fps,
    long   RenderWallclockMs,
    long   GpuSecondsThousandths,
    long   PeakVramMb,
    bool   AllInnovationsWitnessed,
    string BrotherVerdict,
    string ContentIdBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag            = "cinema.poc30s.completion.v1";
    public const int    DurationFloorSeconds = 30;
    public const int    DurationCeilSeconds  = 31;
    public const long   RenderWallclockMsMax = 1_800_000;     // 30 min
    public const long   GpuSecondsThousandthsMax = 180_000_000; // 50 GPU-hrs
    public const long   PeakVramMbMax        = 8192;          // 8 GB
}
