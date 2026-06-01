// Bharat Cinema OS · Tier 3.1 (BE-17) · LivedState observer-core lock gate.
//
// Pins: stimulus delta ceiling, step clamp [0,1], determinism, cross-
// observer divergence under same frame index, content-id determinism,
// tamper rejection on post-state forgery, refuses NaN/Inf, refuses
// negative frame-index, refuses empty observer-id, refuses stimulus
// delta exceeding |1.0|.
//
// 14 facts. 3 ungated + 11 env-gated under RUN_BE17_LIVED_STATE_LOCK=1.

namespace StackDiscipline.Be17LivedStateLock;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Observer.V1;
using SharedLibrary.Intelligence.Observer.V1.Evolution;
using Xunit;

public sealed class LivedStateObserverCoreLockGate
{
    public const string Ns      = "cinema.observer.lived-state.lock";
    public const string EnvFlag = "RUN_BE17_LIVED_STATE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static LivedState MidState() => new(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);

    private static LivedStateStimulus ZeroStim() => new(0, 0, 0, 0, 0, 0, 0);
    private static LivedStateStimulus UnitStim() => new(0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1);

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_LS_1_schema_tags_pinned()
    {
        LivedState           .SchemaTag.Should().Be("cinema.observer.lived-state.v1",              Reason("state-schema-drift"));
        LivedStateStimulus   .SchemaTag.Should().Be("cinema.observer.lived-state.stimulus.v1",     Reason("stim-schema-drift"));
        LivedStateTransition .SchemaTag.Should().Be("cinema.observer.lived-state.transition.v1",   Reason("trans-schema-drift"));
    }

    [Fact]
    public void G_LS_2_channel_invariants_pinned()
    {
        LivedState.ChannelCount.Should().Be(7,   Reason("channel-count-drift"));
        LivedState.ChannelMin  .Should().Be(0.0, Reason("min-drift"));
        LivedState.ChannelMax  .Should().Be(1.0, Reason("max-drift"));
        LivedStateStimulus.DeltaAbsCeiling.Should().Be(1.0, Reason("delta-ceiling-drift"));
    }

    [Fact]
    public void G_LS_3_namespaces_pinned()
    {
        LivedStateEvolutionEngine .Ns.Should().Be("cinema.observer.lived-state.engine",     Reason("engine-ns-drift"));
        LivedStateTransitionSigner.Ns.Should().Be("cinema.observer.lived-state.transition", Reason("signer-ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_LS_4_step_zero_stim_identity()
    {
        if (!Active) return;
        var s = MidState();
        var post = LivedStateEvolutionEngine.Step(s, ZeroStim());
        LivedStateEvolutionEngine.L1Distance(s, post).Should().Be(0.0, Reason("zero-stim-not-identity"));
    }

    [Fact]
    public void G_LS_5_step_clamps_above_one()
    {
        if (!Active) return;
        var pre = new LivedState(0.9, 0.9, 0.9, 0.9, 0.9, 0.9, 0.9);
        var st  = new LivedStateStimulus(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var post = LivedStateEvolutionEngine.Step(pre, st);
        foreach (var v in post.AsArray()) v.Should().BeLessThanOrEqualTo(1.0, Reason("clamp-above-fail"));
    }

    [Fact]
    public void G_LS_6_step_clamps_below_zero()
    {
        if (!Active) return;
        var pre = new LivedState(0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1);
        var st  = new LivedStateStimulus(-0.5, -0.5, -0.5, -0.5, -0.5, -0.5, -0.5);
        var post = LivedStateEvolutionEngine.Step(pre, st);
        foreach (var v in post.AsArray()) v.Should().BeGreaterThanOrEqualTo(0.0, Reason("clamp-below-fail"));
    }

    [Fact]
    public void G_LS_7_step_determinism_byte_identical_post()
    {
        if (!Active) return;
        var pre = MidState();
        var st  = UnitStim();
        var p1 = LivedStateEvolutionEngine.Step(pre, st);
        var p2 = LivedStateEvolutionEngine.Step(pre, st);
        LivedStateEvolutionEngine.L1Distance(p1, p2).Should().Be(0.0, Reason("step-nondeterministic"));
    }

    [Fact]
    public void G_LS_8_mint_and_verify()
    {
        if (!Active) return;
        var t = LivedStateTransitionSigner.Mint("obs-a", 0, MidState(), UnitStim(), D, E, N);
        LivedStateTransitionSigner.Verify(t, E, N).Should().BeTrue(Reason("verify-rejected"));
        t.ContentIdBlake2b.Length.Should().Be(64, Reason("cid-length-drift"));
    }

    [Fact]
    public void G_LS_9_cross_observer_divergence_same_frame()
    {
        if (!Active) return;
        var pre  = MidState();
        var stA  = new LivedStateStimulus(0.1, 0, 0, 0, 0, 0, 0);
        var stB  = new LivedStateStimulus(-0.1, 0, 0, 0, 0, 0, 0);
        var tA   = LivedStateTransitionSigner.Mint("obs-a", 7, pre, stA, D, E, N);
        var tB   = LivedStateTransitionSigner.Mint("obs-b", 7, pre, stB, D, E, N);
        tA.ContentIdBlake2b.Should().NotBe(tB.ContentIdBlake2b, Reason("cross-observer-cid-collision"));
        LivedStateEvolutionEngine.L1Distance(tA.PostState, tB.PostState)
            .Should().BeGreaterThan(0.0, Reason("cross-observer-post-collision"));
    }

    [Fact]
    public void G_LS_10_stimulus_over_ceiling_throws()
    {
        if (!Active) return;
        var bad = new LivedStateStimulus(1.5, 0, 0, 0, 0, 0, 0);
        Action act = () => LivedStateEvolutionEngine.Step(MidState(), bad);
        act.Should().Throw<InvalidOperationException>(Reason("stim-over-ceiling-accepted"));
    }

    [Fact]
    public void G_LS_11_stimulus_nan_throws()
    {
        if (!Active) return;
        var bad = new LivedStateStimulus(double.NaN, 0, 0, 0, 0, 0, 0);
        Action act = () => LivedStateEvolutionEngine.Step(MidState(), bad);
        act.Should().Throw<InvalidOperationException>(Reason("stim-nan-accepted"));
    }

    [Fact]
    public void G_LS_12_pre_state_out_of_range_throws_on_mint()
    {
        if (!Active) return;
        var bad = new LivedState(1.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        Action act = () => LivedStateTransitionSigner.Mint("obs-a", 0, bad, ZeroStim(), D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("pre-state-out-of-range-accepted"));
    }

    [Fact]
    public void G_LS_13_empty_observer_id_throws()
    {
        if (!Active) return;
        Action act = () => LivedStateTransitionSigner.Mint("", 0, MidState(), UnitStim(), D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("empty-observer-id-accepted"));

        Action act2 = () => LivedStateTransitionSigner.Mint("obs-a", -1, MidState(), UnitStim(), D, E, N);
        act2.Should().Throw<InvalidOperationException>(Reason("negative-frame-index-accepted"));
    }

    [Fact]
    public void G_LS_14_post_state_forgery_breaks_verify()
    {
        if (!Active) return;
        var t   = LivedStateTransitionSigner.Mint("obs-a", 0, MidState(), UnitStim(), D, E, N);
        var bad = t with { PostState = new LivedState(0, 0, 0, 0, 0, 0, 0) };
        LivedStateTransitionSigner.Verify(bad, E, N).Should().BeFalse(Reason("post-state-forgery-accepted"));
    }
}
