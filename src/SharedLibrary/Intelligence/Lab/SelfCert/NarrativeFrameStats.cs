// Bharat Cinema OS · Stage-1 Development · E0.5.S4 — Narrative probe input.
//
// Each score is in [0,1] OR <see cref="double.NaN"/> to signal the
// upstream lifter (P0e hook scorer, P0k ReflectivePass) hasn't been
// wired yet for this clip — the probe emits Skipped in that case.
//
// Charter rules: §6 sealed record primary-ctor only; §12 honest
// scope — NaN sentinel keeps the spine usable before the live
// lifter ships in S5/S6.

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Per-clip narrative scores consumed by <see cref="NarrativeQualityProbe"/>.
/// Use <see cref="double.NaN"/> to signal "no upstream data".
/// </summary>
public sealed record NarrativeFrameStats(
    double HookScore,
    double KeptPromiseScore,
    double BeatOnMusicScore,
    double ReflectiveScore);
