// Bharat Cinema OS · Stage-1 Development · E0.5.S1 — Self-Cert
// per-axis verdict sealed record.
//
// Charter rules honoured:
//   #6 sealed record, primary-ctor only.
//   #5 reason-trace: every verdict carries a Reason string that
//      echoes axis + threshold for replay.
//   #12 honest scope: this record is *just data*. No logic. The
//                     probes (S2/S3/S4) produce it; the aggregator
//                     (S5) consumes it; the receipt (S1) carries it.

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Per-axis verdict emitted by any probe.
///
/// Axis      = one of <see cref="SelfCertAxis"/>.
/// Score     = probe's raw score in [0,1] (or NaN when privacy-frozen
///             or skipped). The probe MUST normalise to [0,1] so the
///             aggregator can apply uniform threshold logic.
/// Threshold = the bar this axis had to clear at this tier.
/// Verdict   = <see cref="SelfCertAxis.VerdictPass"/> /
///             <see cref="SelfCertAxis.VerdictFail"/> /
///             <see cref="SelfCertAxis.VerdictSkipped"/> /
///             <see cref="SelfCertAxis.VerdictFrozen"/>.
/// Reason    = human-readable trace, MUST contain the probe Ns.
/// </summary>
public sealed record SelfCertVerdict(
    string Axis,
    double Score,
    double Threshold,
    string Verdict,
    string Reason);
