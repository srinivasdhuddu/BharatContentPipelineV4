// E13.T4 — Beat extractor (KAN-259).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Thermo.V1.Beat;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using SharedLibrary.Intelligence.Thermo.V1.Flux;
using Xunit;

namespace IntegrationTests.Thermo;

[Trait("Phase", "Real-Thermo-T4")]
public sealed class BeatExtractorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static PressureFieldSnapshot Snap()
    {
        var cells = ImmutableArray.Create(
            new PressureCell("a", 2_000_000L, "shanta", 1_000_000L),
            new PressureCell("b",   500_000L, "veera",  1_000_000L),
            new PressureCell("c", 1_000_000L, "karuna", 1_000_000L));
        return PressureFieldSnapshotSigner.Sign(
            PressureFieldSnapshotSigner.Assemble("r-01", 0, cells), D, E, N);
    }

    private static ImmutableArray<PressureEdge> Edges() => ImmutableArray.Create(
        new PressureEdge("a", "b", 500_000L),   // flux = +750_000
        new PressureEdge("b", "c", 250_000L));  // flux = -125_000

    private static PressureFluxResult Flux(PressureFieldSnapshot s) =>
        PressureFluxComputer.Compute(s, Edges(), D, E, N);

    [Fact]
    public void High_Threshold_Suppresses_All_Beats()
    {
        var beats = BeatExtractor.Extract(Snap(), Flux(Snap()), 10_000_000L, "r-01", 0, D, E, N);
        beats.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Threshold_500k_Yields_One_Beat()
    {
        var beats = BeatExtractor.Extract(Snap(), Flux(Snap()), 500_000L, "r-01", 0, D, E, N);
        beats.Length.Should().Be(1);
        beats[0].NodeIdSource.Should().Be("a");
        beats[0].NodeIdTarget.Should().Be("b");
        beats[0].PressureDeltaMicro.Should().Be(750_000L);
        beats[0].RasaSource.Should().Be("shanta");
        beats[0].RasaTarget.Should().Be("veera");
        BeatExtractor.Verify(beats[0], E, N).Should().BeTrue();
    }

    [Fact]
    public void Negative_Flux_Inverts_Source_Target()
    {
        var beats = BeatExtractor.Extract(Snap(), Flux(Snap()), 100_000L, "r-01", 0, D, E, N);
        beats.Length.Should().Be(2);
        // edge b→c with flux=-125_000 ⇒ source=c, target=b
        var second = beats[1];
        second.NodeIdSource.Should().Be("c");
        second.NodeIdTarget.Should().Be("b");
        second.PressureDeltaMicro.Should().Be(125_000L);
    }

    [Fact]
    public void Reason_Trace_Carries_Ns_Step_And_Delta()
    {
        var beats = BeatExtractor.Extract(Snap(), Flux(Snap()), 500_000L, "r-01", 7, D, E, N);
        beats[0].ReasonTrace.Should().StartWith("cinema.thermo.beat|step:7|");
        beats[0].ReasonTrace.Should().Contain("delta:750000");
        beats[0].AtStepIndex.Should().Be(7);
    }

    [Fact]
    public void Refuses_Snapshot_Unsigned()
    {
        var s = Snap() with { SignatureHex = "" };
        Action act = () => BeatExtractor.Extract(s, Flux(Snap()), 1_000L, "r-01", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.beat|snapshot-unsigned");
    }

    [Fact]
    public void Refuses_Flux_Unsigned()
    {
        var f = Flux(Snap()) with { SignatureHex = "" };
        Action act = () => BeatExtractor.Extract(Snap(), f, 1_000L, "r-01", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.beat|flux-unsigned");
    }

    [Fact]
    public void Refuses_Snapshot_Flux_Mismatch()
    {
        var s1 = Snap();
        var s2 = PressureFieldSnapshotSigner.Sign(
            PressureFieldSnapshotSigner.Assemble("r-01", 1, s1.Cells), D, E, N);
        var f = Flux(s2);
        Action act = () => BeatExtractor.Extract(s1, f, 1_000L, "r-01", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.beat|snapshot-flux-mismatch");
    }

    [Fact]
    public void Refuses_Threshold_Zero()
    {
        Action act = () => BeatExtractor.Extract(Snap(), Flux(Snap()), 0, "r-01", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.beat|threshold-non-positive");
    }

    [Fact]
    public void Refuses_Run_Id_Empty()
    {
        Action act = () => BeatExtractor.Extract(Snap(), Flux(Snap()), 1, "", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.beat|run-id-empty");
    }

    [Fact]
    public void Refuses_Step_Index_Negative()
    {
        Action act = () => BeatExtractor.Extract(Snap(), Flux(Snap()), 1, "r-01", -1, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.beat|at-step-index-negative");
    }

    [Fact]
    public void Determinism_Same_Inputs_Same_Beat_Hashes()
    {
        var a = BeatExtractor.Extract(Snap(), Flux(Snap()), 500_000L, "r-01", 0, D, E, N);
        var b = BeatExtractor.Extract(Snap(), Flux(Snap()), 500_000L, "r-01", 0, D, E, N);
        a.Select(x => x.ReceiptHashBlake2b).Should().Equal(b.Select(x => x.ReceiptHashBlake2b));
    }

    [Fact]
    public void Tamper_Beat_Breaks_Verify()
    {
        var beats = BeatExtractor.Extract(Snap(), Flux(Snap()), 500_000L, "r-01", 0, D, E, N);
        BeatExtractor.Verify(beats[0] with { PressureDeltaMicro = 0 }, E, N).Should().BeFalse();
    }
}
