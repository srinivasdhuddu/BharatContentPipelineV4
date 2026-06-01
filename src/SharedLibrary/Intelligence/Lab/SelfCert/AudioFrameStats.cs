// Bharat Cinema OS · Stage-1 Development · E0.5.S3 — Audio probe input.
//
// Pre-extracted EBU R128 statistics. The probe is pure over this
// record; live ffmpeg `ebur128`/`astats`/`silencedetect` runs are
// gated by RUN_SELFCERT_AUDIO_LIVE=1 in S6.
//
// Conventions:
//   IntegratedLufs   — EBU R128 integrated loudness (negative dB).
//                       -14 = streaming target, -23 = broadcast.
//   TruePeakDbTp     — max true peak in dBTP. Ceilings are negative
//                       (e.g. -1.0 = 1 dB headroom below 0 dBTP).
//   SilenceRatio     — fraction of audio under silence floor in [0,1].
//   VoiceFraction    — voice classifier output in [0,1]; 0 when
//                       extractor cannot classify (axis is then
//                       Skipped by the probe).

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Per-clip audio statistics consumed by <see cref="AudioQualityProbe"/>.
/// </summary>
public sealed record AudioFrameStats(
    double DurationSeconds,
    double IntegratedLufs,
    double TruePeakDbTp,
    double SilenceRatio,
    double VoiceFraction);
