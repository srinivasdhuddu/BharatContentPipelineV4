// Bharat Cinema OS · Stage-1 Development · E0.5.S2 — Video probe input.
//
// The probe is a PURE function over already-extracted frame statistics.
// This split keeps the probe deterministic + ffmpeg-free for unit tests.
// Real frame extraction (ffmpeg/OpenCV) lives behind RUN_SELFCERT_FACE=1
// and is wired in S6 alongside the D6.real re-seal.
//
// Charter rules honoured:
//   #6 sealed record, primary-ctor only.
//   #12 honest scope: stats are *input data only*; this record carries
//                     no logic. All thresholding lives in the probe.

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Per-clip frame statistics consumed by <see cref="VideoQualityProbe"/>.
///
/// Values are pre-normalised by the extractor to keep the probe pure.
/// Conventions:
///   <list type="bullet">
///     <item>FrameCount, FaceFrameCount, SceneCutCount: non-negative.</item>
///     <item>DurationSeconds: > 0 for any analysable clip.</item>
///     <item>MeanPixelDelta: mean absolute frame-to-frame luma delta in [0,1].
///           A frozen gradient or static slideshow yields ~0.</item>
///     <item>MaxFrozenRunFraction: longest contiguous run of near-zero
///           delta frames as a fraction of FrameCount, in [0,1].</item>
///     <item>MeanLuma: mean luma across all frames in [0,1].</item>
///   </list>
/// </summary>
public sealed record VideoFrameStats(
    int    FrameCount,
    double DurationSeconds,
    double MeanPixelDelta,
    double MaxFrozenRunFraction,
    int    SceneCutCount,
    double MeanLuma,
    int    FaceFrameCount);
