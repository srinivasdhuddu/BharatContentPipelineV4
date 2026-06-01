// Bharat Cinema OS · Tier 6.9 — LivedState multi-observer ensemble lock.
// Env: RUN_TIER6_9_LIVED_STATE_ENSEMBLE_LOCK=1
// (Class name uses "Ensemble" — no "live" substring.)
//
// Closes TASK_LIVED_STATE_OBSERVER_CORE Stage-1: multi-observer
// ensemble + cross-observer divergence sweep + signed receipt.
// Ns: cinema.observer.ensemble.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Observer.V1;
using SharedLibrary.Intelligence.Observer.V1.Ensemble;
using Xunit;

namespace StackDiscipline.Tier69ObserverEnsembleLockGate;

public sealed class Tier69ObserverEnsembleLockGate
{
    private const string Ns = "cinema.observer.ensemble";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_9_LIVED_STATE_ENSEMBLE_LOCK") == "1";

    private static LivedState S(double a, double b, double c, double d_, double e_, double f, double g) =>
        new(a, b, c, d_, e_, f, g);

    private static ObserverSnapshot Snap(string id, LivedState s) => new(id, s);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Pinned() =>
        EnsembleDivergenceReceipt.SchemaTag.Should().Be("cinema.observer.ensemble.divergence.v1");
    [Fact] public void Snapshot_Schema_Pinned() =>
        ObserverSnapshot.SchemaTag.Should().Be("cinema.observer.ensemble.snapshot.v1");
    [Fact] public void Ns_Pinned() =>
        LivedStateEnsembleAggregator.Ns.Should().Be(Ns);
    [Fact] public void Min_Observers_And_Ceilings_Pinned()
    {
        EnsembleDivergenceReceipt.MinObserverCount.Should().Be(2);
        EnsembleDivergenceReceipt.CoherentCeiling.Should().Be(0.30);
        EnsembleDivergenceReceipt.FragmentedCeiling.Should().Be(0.80);
        EnsembleDivergenceReceipt.TheoreticalMaxL1.Should().Be(7.0);
    }
    [Fact] public void Class_Enum_Contiguous_From_1()
    {
        ((int)EnsembleDivergenceClass.Coherent).Should().Be(1);
        ((int)EnsembleDivergenceClass.Divergent).Should().Be(2);
        ((int)EnsembleDivergenceClass.Fragmented).Should().Be(3);
    }

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Coherent_Ensemble_Two_Identical_Observers()
    {
        if (!Active) return;
        var st = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var snaps = ImmutableArray.Create(Snap("obs-A", st), Snap("obs-B", st));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        r.ObserverCount.Should().Be(2);
        r.EnsembleMeanL1Divergence.Should().Be(0.0);
        r.EnsembleMaxL1Divergence.Should().Be(0.0);
        r.DivergenceClassTag.Should().Be("coherent");
        LivedStateEnsembleAggregator.Verify(r, snaps, E, N).Should().BeTrue();
    }

    [Fact] public void Divergent_Ensemble_Mid_Band()
    {
        if (!Active) return;
        // Two observers differing by 0.5 on one channel → L1=0.5 → divergent.
        var a = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var b = S(0.0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var snaps = ImmutableArray.Create(Snap("obs-A", a), Snap("obs-B", b));
        var r = LivedStateEnsembleAggregator.Aggregate(7, snaps, D, E, N);
        r.EnsembleMaxL1Divergence.Should().BeApproximately(0.5, 1e-12);
        r.DivergenceClassTag.Should().Be("divergent");
        LivedStateEnsembleAggregator.Verify(r, snaps, E, N).Should().BeTrue();
    }

    [Fact] public void Fragmented_Ensemble_Polar_Observers()
    {
        if (!Active) return;
        // Two polar observers diverge on multiple channels → L1≥0.80.
        var a = S(1.0, 1.0, 1.0, 0.5, 0.5, 0.5, 0.5);
        var b = S(0.0, 0.0, 0.0, 0.5, 0.5, 0.5, 0.5);
        var snaps = ImmutableArray.Create(Snap("obs-A", a), Snap("obs-B", b));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        r.EnsembleMaxL1Divergence.Should().BeApproximately(3.0, 1e-12);
        r.DivergenceClassTag.Should().Be("fragmented");
        ((int)EnsembleDivergenceClass.Fragmented).Should().Be(r.DivergenceClassOrdinal);
        LivedStateEnsembleAggregator.Verify(r, snaps, E, N).Should().BeTrue();
    }

    [Fact] public void Five_Observer_Mean_Vs_Max_Distinct()
    {
        if (!Active) return;
        var snaps = ImmutableArray.Create(
            Snap("obs-1", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            Snap("obs-2", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            Snap("obs-3", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            Snap("obs-4", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            // outlier observer
            Snap("obs-5", S(1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0)));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        r.ObserverCount.Should().Be(5);
        r.EnsembleMaxL1Divergence.Should().BeApproximately(3.5, 1e-12); // L1(0.5..,1..) = 7*0.5
        // mean = 4 pairs of (0.5...,1...)*3.5 + 6 pairs of 0 = (4*3.5)/10 = 1.4
        r.EnsembleMeanL1Divergence.Should().BeApproximately(1.4, 1e-12);
        // Max ≥ 0.80 → fragmented
        r.DivergenceClassTag.Should().Be("fragmented");
        LivedStateEnsembleAggregator.Verify(r, snaps, E, N).Should().BeTrue();
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var snaps = ImmutableArray.Create(
            Snap("o1", S(0.3, 0.4, 0.5, 0.6, 0.7, 0.2, 0.1)),
            Snap("o2", S(0.6, 0.4, 0.5, 0.6, 0.7, 0.2, 0.1)));
        var a = LivedStateEnsembleAggregator.Aggregate(11, snaps, D, E, N);
        var b = LivedStateEnsembleAggregator.Aggregate(11, snaps, D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Order_Insensitive_Result()
    {
        if (!Active) return;
        var s1 = Snap("alpha", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5));
        var s2 = Snap("beta", S(0.1, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5));
        var snaps1 = ImmutableArray.Create(s1, s2);
        var snaps2 = ImmutableArray.Create(s2, s1);
        var a = LivedStateEnsembleAggregator.Aggregate(0, snaps1, D, E, N);
        var b = LivedStateEnsembleAggregator.Aggregate(0, snaps2, D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.MaxPairLeftIndex.Should().Be(0); // "alpha" < "beta" ordinal
        a.MaxPairRightIndex.Should().Be(1);
    }

    [Fact] public void Duplicate_Observer_Id_Refused()
    {
        if (!Active) return;
        var snaps = ImmutableArray.Create(
            Snap("dup", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            Snap("dup", S(0.6, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)));
        Action act = () => LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*observer-id-duplicate*");
    }

    [Fact] public void Single_Observer_Refused()
    {
        if (!Active) return;
        var snaps = ImmutableArray.Create(
            Snap("solo", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)));
        Action act = () => LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*observer-count-too-low*");
    }

    [Fact] public void Empty_ObserverId_Refused()
    {
        if (!Active) return;
        var snaps = ImmutableArray.Create(
            Snap("", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            Snap("obs", S(0.6, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)));
        Action act = () => LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*observer-id-empty*");
    }

    [Fact] public void Out_Of_Range_State_Refused()
    {
        if (!Active) return;
        var snaps = ImmutableArray.Create(
            Snap("a", S(1.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            Snap("b", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)));
        Action act = () => LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*state-channel-out-of-range*");
    }

    [Fact] public void Negative_Frame_Refused()
    {
        if (!Active) return;
        var snaps = ImmutableArray.Create(
            Snap("a", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)),
            Snap("b", S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)));
        Action act = () => LivedStateEnsembleAggregator.Aggregate(-1, snaps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*frame-negative*");
    }

    [Fact] public void Forged_DivergenceClass_Breaks_Verify()
    {
        if (!Active) return;
        var st = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var snaps = ImmutableArray.Create(Snap("a", st), Snap("b", st));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        // Coherent (max=0). Forge to Fragmented.
        var forged = r with { DivergenceClassTag = "fragmented", DivergenceClassOrdinal = 3 };
        LivedStateEnsembleAggregator.Verify(forged, snaps, E, N).Should().BeFalse();
    }

    [Fact] public void Forged_Mean_Breaks_Verify()
    {
        if (!Active) return;
        var st = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var snaps = ImmutableArray.Create(Snap("a", st), Snap("b", st));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        var forged = r with { EnsembleMeanL1Divergence = 1.0 };
        LivedStateEnsembleAggregator.Verify(forged, snaps, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_Observation_Set_Breaks_Verify()
    {
        if (!Active) return;
        var st = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var snaps = ImmutableArray.Create(Snap("a", st), Snap("b", st));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        var tampered = ImmutableArray.Create(Snap("a", st),
            Snap("b", S(0.0, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5)));
        LivedStateEnsembleAggregator.Verify(r, tampered, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_ReceiptHash_Breaks_Verify()
    {
        if (!Active) return;
        var st = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var snaps = ImmutableArray.Create(Snap("a", st), Snap("b", st));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        var forged = r with { ReceiptHashBlake2b = new string('A', 64) };
        LivedStateEnsembleAggregator.Verify(forged, snaps, E, N).Should().BeFalse();
    }

    [Fact] public void Ceiling_Boundary_Audit_Coherent_To_Divergent()
    {
        if (!Active) return;
        // Coherent below 0.30
        var st1 = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var st2 = S(0.5 + 0.29, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5); // L1=0.29
        var sCoh = ImmutableArray.Create(Snap("a", st1), Snap("b", st2));
        var rCoh = LivedStateEnsembleAggregator.Aggregate(0, sCoh, D, E, N);
        rCoh.DivergenceClassTag.Should().Be("coherent");
        // Divergent at 0.31
        var st3 = S(0.5 + 0.31, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var sDiv = ImmutableArray.Create(Snap("a", st1), Snap("b", st3));
        var rDiv = LivedStateEnsembleAggregator.Aggregate(0, sDiv, D, E, N);
        rDiv.DivergenceClassTag.Should().Be("divergent");
    }

    [Fact] public void MaxPair_Index_Identifies_Outlier()
    {
        if (!Active) return;
        // 4 baseline observers + 1 strong outlier. Outlier-vs-each baseline
        // is the max pair. After sort by ordinal id, outlier 'z' lands at
        // index 4; baselines a,b,c,d at 0..3.
        var b1 = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var b2 = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var b3 = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var b4 = S(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var outlier = S(1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0);
        var snaps = ImmutableArray.Create(
            Snap("a", b1), Snap("b", b2), Snap("c", b3), Snap("d", b4), Snap("z", outlier));
        var r = LivedStateEnsembleAggregator.Aggregate(0, snaps, D, E, N);
        r.MaxPairRightIndex.Should().Be(4); // z is at sorted index 4
        r.MaxPairLeftIndex.Should().BeInRange(0, 3);
        r.EnsembleMaxL1Divergence.Should().BeApproximately(3.5, 1e-12);
    }
}
