// Bharat Cinema OS · Tier 2.14 · CCL Felt-Fidelity axis lock gate.
//
// Pins:
//   - LivedState 7-channel observer-core
//   - CclVerificationAxes v0 catalogue (5) preserved + v1 extended (6)
//     with axis-felt-fidelity in ordinal position 2
//   - CclFeltFidelityScore deterministic mapping to [0, 10000] bp
//   - Felt-Fidelity verdict integrates with existing
//     CclAxisDeclaration / CclAxisObservation / CclVerifier.VerifyAxis
//
// 13 facts. 3 ungated pins + 10 env-gated under RUN_CCL_FELT_FIDELITY_LOCK=1.

namespace StackDiscipline.CclFeltFidelityLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ccl.V1.Verifier;
using SharedLibrary.Intelligence.Observer.V1;
using Xunit;

public sealed class CclFeltFidelityLockGate
{
    public const string Ns      = "cinema.ccl.felt-fidelity.lock";
    public const string EnvFlag = "RUN_CCL_FELT_FIDELITY_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private const string CompRef = "comp-felt-fidelity-fixture";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static LivedState Mid() => new(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
    private static LivedState Zero() => new(0, 0, 0, 0, 0, 0, 0);
    private static LivedState One()  => new(1, 1, 1, 1, 1, 1, 1);

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_CFF_1_lived_state_schema_and_channels()
    {
        LivedState.SchemaTag.Should().Be("cinema.observer.lived-state.v1", Reason("schema-drift"));
        LivedState.ChannelCount.Should().Be(7, Reason("channel-count-drift"));
        LivedState.ChannelMin.Should().Be(0.0, Reason("min-drift"));
        LivedState.ChannelMax.Should().Be(1.0, Reason("max-drift"));
    }

    [Fact]
    public void G_CFF_2_v0_axes_preserved_at_five_v1_extended_six()
    {
        CclVerificationAxes.Axes.Count.Should().Be(5, Reason("v0-broken"));
        CclVerificationAxes.ExtendedAxes.Count.Should().Be(6, Reason("v1-extended-count"));
        CclVerificationAxes.ExtendedAxes[2].Should().Be("axis-felt-fidelity", Reason("felt-fidelity-position-drift"));
        CclVerificationAxes.FeltFidelity.Should().Be("axis-felt-fidelity", Reason("felt-fidelity-tag-drift"));
    }

    [Fact]
    public void G_CFF_3_score_ns_and_range_pinned()
    {
        CclFeltFidelityScore.Ns.Should().Be("cinema.ccl.felt-fidelity", Reason("ns-drift"));
        CclFeltFidelityScore.MinBp.Should().Be(0,     Reason("min-bp-drift"));
        CclFeltFidelityScore.MaxBp.Should().Be(10000, Reason("max-bp-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_CFF_4_perfect_alignment_scores_10000()
    {
        if (!Active) return;
        var traj = new List<LivedState> { Mid(), Mid(), Mid() };
        CclFeltFidelityScore.Score(traj, Mid()).Should().Be(10000, Reason("perfect-alignment-drift"));
    }

    [Fact]
    public void G_CFF_5_max_divergence_scores_zero()
    {
        if (!Active) return;
        var traj = new List<LivedState> { Zero(), Zero(), Zero() };
        CclFeltFidelityScore.Score(traj, One()).Should().Be(0, Reason("max-divergence-drift"));
    }

    [Fact]
    public void G_CFF_6_partial_divergence_in_open_interval()
    {
        if (!Active) return;
        var traj = new List<LivedState> { Mid(), Mid() };
        var bp = CclFeltFidelityScore.Score(traj, new LivedState(1, 1, 1, 1, 1, 1, 1));
        bp.Should().BeInRange(4500, 5500, Reason("mid-vs-one-score-out-of-band"));
    }

    [Fact]
    public void G_CFF_7_empty_trajectory_throws()
    {
        if (!Active) return;
        Action act = () => CclFeltFidelityScore.Score(new List<LivedState>(), Mid());
        act.Should().Throw<InvalidOperationException>(Reason("empty-trajectory-accepted"));
    }

    [Fact]
    public void G_CFF_8_intent_out_of_range_throws()
    {
        if (!Active) return;
        var traj = new List<LivedState> { Mid() };
        var bad  = new LivedState(0, 0, 0, 0, 0, 0, 1.5);
        Action act = () => CclFeltFidelityScore.Score(traj, bad);
        act.Should().Throw<InvalidOperationException>(Reason("intent-out-of-range-accepted"));
    }

    [Fact]
    public void G_CFF_9_trajectory_state_out_of_range_throws()
    {
        if (!Active) return;
        var traj = new List<LivedState> { Mid(), new(-0.1, 0, 0, 0, 0, 0, 0) };
        Action act = () => CclFeltFidelityScore.Score(traj, Mid());
        act.Should().Throw<InvalidOperationException>(Reason("trajectory-out-of-range-accepted"));
    }

    [Fact]
    public void G_CFF_10_score_is_deterministic()
    {
        if (!Active) return;
        var traj = new List<LivedState> { new(0.4, 0.6, 0.5, 0.7, 0.3, 0.5, 0.5), Mid() };
        var intent = new LivedState(0.5, 0.5, 0.6, 0.6, 0.4, 0.5, 0.5);
        var s1 = CclFeltFidelityScore.Score(traj, intent);
        var s2 = CclFeltFidelityScore.Score(traj, intent);
        s1.Should().Be(s2, Reason("non-deterministic-score"));
    }

    [Fact]
    public void G_CFF_11_felt_fidelity_observation_signs_and_verifies()
    {
        if (!Active) return;
        var traj   = new List<LivedState> { Mid(), Mid() };
        var bp     = CclFeltFidelityScore.Score(traj, Mid());
        var rawObs = CclAxisObservationSigner.Assemble(CompRef, 0, CclVerificationAxes.FeltFidelity, bp);
        var signed = CclAxisObservationSigner.Sign(rawObs, D, E, N);
        CclAxisObservationSigner.Verify(signed, E, N).Should().BeTrue(Reason("observation-verify-rejected"));
        signed.Axis.Should().Be("axis-felt-fidelity", Reason("axis-axis-drift"));
        signed.ObservedValueBp.Should().Be(10000, Reason("observed-bp-drift"));
    }

    [Fact]
    public void G_CFF_12_felt_fidelity_verdict_pass_when_within_tolerance()
    {
        if (!Active) return;
        var traj    = new List<LivedState> { Mid(), Mid() };
        var bp      = CclFeltFidelityScore.Score(traj, new LivedState(0.6, 0.6, 0.6, 0.6, 0.6, 0.6, 0.6));
        // bp ≈ 9000 (delta 0.1 per ch / 7 = 0.0143, 1-0.0143 = 0.9857 → 9857 actually).
        var rawDecl = CclAxisDeclarationSigner.Assemble(CompRef, 0, CclVerificationAxes.FeltFidelity, expectedValueBp: 9500, toleranceBp: 1000);
        var rawObs  = CclAxisObservationSigner .Assemble(CompRef, 0, CclVerificationAxes.FeltFidelity, observedValueBp: bp);
        var sDecl = CclAxisDeclarationSigner.Sign(rawDecl, D, E, N);
        var sObs  = CclAxisObservationSigner .Sign(rawObs,  D, E, N);
        var v     = CclVerifier.VerifyAxis(sDecl, sObs);
        v.Pass.Should().BeTrue(Reason("verdict-fail-on-within-tolerance"));
        v.ReasonTraceTag.Should().Contain("axis-felt-fidelity", Reason("verdict-axis-tag-missing"));
    }

    [Fact]
    public void G_CFF_13_felt_fidelity_verdict_fail_when_outside_tolerance()
    {
        if (!Active) return;
        // Big divergence: all zero trajectory vs one intent → bp=0; declared 9500/tol 1000 → fail.
        var traj    = new List<LivedState> { Zero(), Zero() };
        var bp      = CclFeltFidelityScore.Score(traj, One());
        var rawDecl = CclAxisDeclarationSigner.Assemble(CompRef, 0, CclVerificationAxes.FeltFidelity, 9500, 1000);
        var rawObs  = CclAxisObservationSigner .Assemble(CompRef, 0, CclVerificationAxes.FeltFidelity, bp);
        var sDecl = CclAxisDeclarationSigner.Sign(rawDecl, D, E, N);
        var sObs  = CclAxisObservationSigner .Sign(rawObs,  D, E, N);
        var v     = CclVerifier.VerifyAxis(sDecl, sObs);
        v.Pass.Should().BeFalse(Reason("verdict-pass-on-max-divergence"));
    }
}
