// E13.T6 — End-to-end finite-volume reseal (KAN-261).
//
// Builds a 4-node × 4-edge pressure field, steps the solver 4 ticks,
// extracts beats per step, and pins the multi-step run into a
// signed timeline receipt mirror of TierE/TierC H6 pattern.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Thermo.V1.Beat;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using SharedLibrary.Intelligence.Thermo.V1.Flux;
using SharedLibrary.Intelligence.Thermo.V1.Solver;
using SharedLibrary.Intelligence.Thermo.V1.Timeline;
using Xunit;

namespace IntegrationTests.Thermo;

[Trait("Phase", "Real-Thermo-T6")]
public sealed class T6ThermoResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record Run(
        ImmutableArray<PressureFieldSnapshot> Snapshots,
        ImmutableArray<PressureFluxResult> Fluxes,
        ImmutableArray<PressureStepReceipt> StepReceipts,
        ImmutableArray<EmergentBeat> AllBeats,
        BeatTimelineReceipt Timeline);

    private static ImmutableArray<PressureCell> Cells(long pA = 2_000_000L, long pB = 500_000L, long pC = 1_000_000L, long pD = 250_000L) =>
        ImmutableArray.Create(
            new PressureCell("a", pA, "shanta", 1_000_000L),
            new PressureCell("b", pB, "veera",  1_000_000L),
            new PressureCell("c", pC, "karuna", 1_000_000L),
            new PressureCell("d", pD, "raudra", 1_000_000L));

    private static ImmutableArray<PressureEdge> Edges(long cond = 500_000L) =>
        ImmutableArray.Create(
            new PressureEdge("a", "b", cond),
            new PressureEdge("b", "c", cond),
            new PressureEdge("c", "d", cond),
            new PressureEdge("d", "a", cond));

    private static Run Build(string runId = "r-thermo", long dt = 1_000_000L, long threshold = 100_000L,
                              ImmutableArray<PressureCell> initCells = default,
                              ImmutableArray<PressureEdge> edges = default,
                              int steps = 4)
    {
        if (initCells.IsDefault) initCells = Cells();
        if (edges.IsDefault) edges = Edges();

        var snaps = new List<PressureFieldSnapshot>();
        var fluxes = new List<PressureFluxResult>();
        var receipts = new List<PressureStepReceipt>();
        var beats = new List<EmergentBeat>();

        var current = PressureFieldSnapshotSigner.Sign(
            PressureFieldSnapshotSigner.Assemble(runId, 0, initCells), D, E, N);
        snaps.Add(current);

        for (int s = 0; s < steps; s++)
        {
            var f = PressureFluxComputer.Compute(current, edges, D, E, N);
            fluxes.Add(f);
            var stepBeats = BeatExtractor.Extract(current, f, threshold, runId, current.StepIndex, D, E, N);
            beats.AddRange(stepBeats);

            var (next, receipt) = ThermoSolver.Step(current, f, dt, D, E, N);
            snaps.Add(next);
            receipts.Add(receipt);
            current = next;
        }

        var beatsArr = ImmutableArray.Create(beats.ToArray());
        var timeline = BeatTimelineSigner.Sign(
            BeatTimelineSigner.Assemble(runId, 0, steps - 1, beatsArr, E, N), D, E, N);

        return new Run(
            ImmutableArray.Create(snaps.ToArray()),
            ImmutableArray.Create(fluxes.ToArray()),
            ImmutableArray.Create(receipts.ToArray()),
            beatsArr,
            timeline);
    }

    [Fact]
    public void Full_Run_Every_Receipt_Verifies()
    {
        var r = Build();
        r.Snapshots.All(s => PressureFieldSnapshotSigner.Verify(s, E, N)).Should().BeTrue();
        r.Fluxes.All(f => PressureFluxComputer.Verify(f, E, N)).Should().BeTrue();
        r.StepReceipts.All(s => ThermoSolver.Verify(s, E, N)).Should().BeTrue();
        r.AllBeats.All(b => BeatExtractor.Verify(b, E, N)).Should().BeTrue();
        BeatTimelineSigner.Verify(r.Timeline, E, N).Should().BeTrue();
    }

    [Fact]
    public void Step_Receipts_Chain_Snapshot_Hashes()
    {
        var r = Build();
        for (int i = 0; i < r.StepReceipts.Length; i++)
        {
            r.StepReceipts[i].SnapshotFromHashBlake2b.Should().Be(r.Snapshots[i].FieldHashBlake2b);
            r.StepReceipts[i].SnapshotToHashBlake2b.Should().Be(r.Snapshots[i + 1].FieldHashBlake2b);
            r.StepReceipts[i].FluxResultHashBlake2b.Should().Be(r.Fluxes[i].ResultHashBlake2b);
        }
    }

    [Fact]
    public void Determinism_Same_Inputs_Same_Timeline_Hash()
    {
        Build().Timeline.ReceiptHashBlake2b.Should().Be(Build().Timeline.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_Different_Conductance_Different_Timeline()
    {
        var a = Build(edges: Edges(500_000L));
        var b = Build(edges: Edges(750_000L));
        a.Timeline.ReceiptHashBlake2b.Should().NotBe(b.Timeline.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_Different_Initial_Pressures_Different_Timeline()
    {
        var a = Build();
        var b = Build(initCells: Cells(pA: 3_000_000L));
        a.Timeline.ReceiptHashBlake2b.Should().NotBe(b.Timeline.ReceiptHashBlake2b);
    }

    [Fact]
    public void Divergence_Different_Dt_Different_Timeline()
    {
        var a = Build(dt: 1_000_000L);
        var b = Build(dt: 2_000_000L);
        a.Timeline.ReceiptHashBlake2b.Should().NotBe(b.Timeline.ReceiptHashBlake2b);
    }

    [Fact]
    public void Threshold_Suppresses_All_Beats_At_High_Cutoff()
    {
        var low = Build(threshold: 100_000L);
        var high = Build(threshold: 100_000_000L);
        low.AllBeats.Length.Should().BeGreaterThan(0);
        high.AllBeats.Length.Should().Be(0);
    }

    [Fact]
    public void Tampered_Snapshot_Mid_Run_Breaks_Chain()
    {
        var r = Build();
        var bad = r.Snapshots[1] with { SignatureHex = "" };
        PressureFieldSnapshotSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Timeline_BeatCount_Matches_All_Beats()
    {
        var r = Build();
        r.Timeline.BeatCount.Should().Be(r.AllBeats.Length);
    }
}
