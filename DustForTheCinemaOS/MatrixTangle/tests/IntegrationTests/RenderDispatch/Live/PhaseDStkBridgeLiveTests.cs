// Phase D5.3 - Real native STK bridge live test.
//
// Excluded from the Vow-11 charter run (FullyQualifiedName contains
// "Live"). Gated on BOTH:
//
//   RUN_REAL_STK=1            - brother explicitly opted into
//                               loading the native stk_bridge
//                               shared library on this host
//   RUN_PHASE_D_STK_E2E=1     - brother explicitly opted into the
//                               D5.3 native-bridge E2E suite
//
// When either env flag is absent, the test silently skips. This is
// the honest contract from the locked plan
// (src/CompletedAlready/_moved/docs/PHASE_D5_BSE_ARCHITECTURE_LOCK_PLAN.md#D5.3):
// real STK 5.0 stk_bridge on this host yields PCM bytes that are
// byte-tolerant within frozen thresholds against the C# reference
// kernels (D5.1 KarplusStrong, D5.2 BandedWaveguide).
//
// Frozen tolerance thresholds (from arch plan §"native-bridge byte
// tolerance"):
//
//   MaxAbsDeltaInt16  ≤   8       (≈ -75 dB FS, sub-perceptual)
//   MeanAbsDeltaDouble ≤  1.0
//   MismatchRatio     ≤   0.05   (≤5% samples may differ at all)
//
// These are deliberately tight: a real C++ STK build with the same
// PRNG seed mix MUST converge to within this band, else the bridge
// is silently semantically diverging.

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.Native.V1;
using SharedLibrary.Intelligence.Bse.V1;
using Xunit;

namespace IntegrationTests.RenderDispatch.Live;

[Trait("Phase", "Phase-D5_3-RealStk-E2E-Live")]
public sealed class PhaseDStkBridgeLiveTests
{
    public const string Ns = "phase-d.real-stk-e2e.live";

    private const string Instrument      = "sitar";
    private const string DrumInstrument  = "tabla";
    private const double F0Sa            = 261.6256;
    private const double DrumF0          = 146.8324;
    private const double DurationSeconds = 0.25;
    private const int    SampleRateHz    = 48000;
    private const double Decay           = 0.996;
    private const long   Seed            = 4242L;

    // Frozen thresholds (locked in arch plan).
    private const int    MaxAbsDelta     = 8;
    private const double MaxMeanAbs      = 1.0;
    private const double MaxMismatchRate = 0.05;

    private static bool LiveEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable("RUN_REAL_STK"),       "1", StringComparison.Ordinal)
     && string.Equals(Environment.GetEnvironmentVariable("RUN_PHASE_D_STK_E2E"), "1", StringComparison.Ordinal);

    [Fact(DisplayName = Ns + " | plucked C++ matches D5.1 C# within frozen tolerance (RUN_REAL_STK=1 + RUN_PHASE_D_STK_E2E=1)")]
    public void Native_Plucked_ByteTolerant_Vs_KarplusStrong_Reference()
    {
        if (!LiveEnabled()) return; // honest silent skip

        StkNativeBridge.IsNativeAvailable().Should().BeTrue(
            Ns + "|native-lib-missing|expected stk_bridge.dll on PATH/LD_LIBRARY_PATH");

        var reference = KarplusStrongStringKernel.Synth(
            Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        var candidate = StkNativeBridge.SynthPlucked(
            Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);

        var report = PcmTolerance.Compare(reference, candidate);

        PcmTolerance.IsWithin(report, MaxAbsDelta, MaxMeanAbs, MaxMismatchRate)
            .Should().BeTrue(
                $"{Ns}|plucked-tolerance-breach|maxAbs={report.MaxAbsDeltaInt16}|"
              + $"meanAbs={report.MeanAbsDeltaDouble:F4}|mismatch={report.MismatchRatio:F4}");
    }

    [Fact(DisplayName = Ns + " | banded C++ matches D5.2 C# within frozen tolerance (RUN_REAL_STK=1 + RUN_PHASE_D_STK_E2E=1)")]
    public void Native_Banded_ByteTolerant_Vs_BandedWaveguide_Reference()
    {
        if (!LiveEnabled()) return; // honest silent skip

        StkNativeBridge.IsNativeAvailable().Should().BeTrue(
            Ns + "|native-lib-missing|expected stk_bridge.dll on PATH/LD_LIBRARY_PATH");

        var reference = BandedWaveguideBarKernel.Synth(
            DrumInstrument, DrumF0, DurationSeconds, SampleRateHz, Seed);
        var candidate = StkNativeBridge.SynthBanded(
            DrumInstrument, DrumF0, DurationSeconds, SampleRateHz, Seed);

        var report = PcmTolerance.Compare(reference, candidate);

        PcmTolerance.IsWithin(report, MaxAbsDelta, MaxMeanAbs, MaxMismatchRate)
            .Should().BeTrue(
                $"{Ns}|banded-tolerance-breach|maxAbs={report.MaxAbsDeltaInt16}|"
              + $"meanAbs={report.MeanAbsDeltaDouble:F4}|mismatch={report.MismatchRatio:F4}");
    }
}
