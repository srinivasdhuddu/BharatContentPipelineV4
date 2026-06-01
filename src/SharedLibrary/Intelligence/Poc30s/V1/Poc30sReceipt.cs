// Bharat Cinema OS · Master Plan Row 4 (POC 30-second real render) · Stage-1 substrate.
//
// Signed receipt schema for the POC 30-second proof-of-concept.
// Cross-binds every artifact (plan, frames, BGM, voice, mp4) plus
// the 5 innovation-witness axes (I1..I5) plus cost telemetry.
//
// Pilot-AGNOSTIC: this record carries no pilot name. The POC is a
// generic clip; the FilmIdentity carrying its journey is supplied
// as data via PerformancePlanHashHex.
//
// Stage-1 contract only: the LIVE producer that emits the real .mp4
// + populates these hashes lives in tests/IntegrationTests under
// brother's machine state, Stage-2 testing-master-epic.
//
// Reason-trace Ns = "cinema.poc30s.receipt".

namespace SharedLibrary.Intelligence.Poc30s.V1;

public sealed record Poc30sReceipt(
    string  Schema,
    string  PocId,
    string  PerformancePlanHashBlake2b,
    string  FrameBundleHashBlake2b,
    string  BgmWavHashBlake2b,
    string  VoiceWavHashBlake2b,
    string  FinalMp4HashBlake2b,
    int     FrameCount,
    int     DurationSeconds,
    int     Width,
    int     Height,
    int     Fps,
    bool    I1_SceneComposition,
    bool    I2_RigAndLipsync,
    bool    I3_AdaptiveBgm,
    bool    I4_WorldReactivity,
    bool    I5_IdentityHashStable,
    long    RenderWallclockMs,
    long    GpuSecondsThousandths,
    long    PeakVramMb,
    string  BrotherVerdict,           // "Pending" | "Accepted" | "NotAccepted"
    string  BrotherVerdictReason,
    string  ReceiptHashBlake2b,
    string  SignatureHex)
{
    public const string SchemaTag = "cinema.poc30s.receipt.v1";

    public const string VerdictPending     = "Pending";
    public const string VerdictAccepted    = "Accepted";
    public const string VerdictNotAccepted = "NotAccepted";

    /// <summary>True when all five innovation axes pass.</summary>
    public bool AllInnovationsWitnessed =>
        I1_SceneComposition && I2_RigAndLipsync && I3_AdaptiveBgm
        && I4_WorldReactivity && I5_IdentityHashStable;
}
