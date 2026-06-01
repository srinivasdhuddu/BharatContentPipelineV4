// E13.T2 — Pressure flux v1 (KAN-257).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using SharedLibrary.Intelligence.Thermo.V1.Flux;
using Xunit;

namespace IntegrationTests.Thermo;

[Trait("Phase", "Real-Thermo-T2")]
public sealed class PressureFluxComputerTests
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
        new PressureEdge("a", "b", 500_000L),
        new PressureEdge("b", "c", 250_000L));

    [Fact]
    public void Computes_And_Signs_Verifies()
    {
        var r = PressureFluxComputer.Compute(Snap(), Edges(), D, E, N);
        PressureFluxComputer.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(PressureFluxResult.SchemaTag);
        r.Fluxes.Length.Should().Be(2);
    }

    [Fact]
    public void Flux_Math_Is_Conductance_Times_Delta_Over_Micro()
    {
        var r = PressureFluxComputer.Compute(Snap(), Edges(), D, E, N);
        // a→b: 500_000 * (2_000_000 - 500_000) / 1_000_000 = 750_000
        r.Fluxes[0].FluxMicro.Should().Be(750_000L);
        // b→c: 250_000 * (500_000 - 1_000_000) / 1_000_000 = -125_000
        r.Fluxes[1].FluxMicro.Should().Be(-125_000L);
    }

    [Fact]
    public void Snapshot_Hash_Bound_Into_Result()
    {
        var s = Snap();
        var r = PressureFluxComputer.Compute(s, Edges(), D, E, N);
        r.SnapshotHashBlake2b.Should().Be(s.FieldHashBlake2b);
    }

    [Fact]
    public void Refuses_Snapshot_Unsigned()
    {
        var s = Snap() with { SignatureHex = "" };
        Action act = () => PressureFluxComputer.Compute(s, Edges(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|snapshot-unsigned");
    }

    [Fact]
    public void Refuses_Edges_Default()
    {
        Action act = () => PressureFluxComputer.Compute(Snap(), default, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|edges-default");
    }

    [Fact]
    public void Refuses_Edges_Empty()
    {
        Action act = () => PressureFluxComputer.Compute(Snap(), ImmutableArray<PressureEdge>.Empty, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|edges-empty");
    }

    [Fact]
    public void Refuses_From_Node_Empty()
    {
        var bad = ImmutableArray.Create(new PressureEdge("", "b", 1));
        Action act = () => PressureFluxComputer.Compute(Snap(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|from-node-empty");
    }

    [Fact]
    public void Refuses_To_Node_Empty()
    {
        var bad = ImmutableArray.Create(new PressureEdge("a", "", 1));
        Action act = () => PressureFluxComputer.Compute(Snap(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|to-node-empty");
    }

    [Fact]
    public void Refuses_Self_Loop()
    {
        var bad = ImmutableArray.Create(new PressureEdge("a", "a", 1));
        Action act = () => PressureFluxComputer.Compute(Snap(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|edge-self-loop");
    }

    [Fact]
    public void Refuses_Conductance_Non_Positive()
    {
        var bad = ImmutableArray.Create(new PressureEdge("a", "b", 0));
        Action act = () => PressureFluxComputer.Compute(Snap(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|conductance-non-positive");
    }

    [Fact]
    public void Refuses_Missing_Node()
    {
        var bad = ImmutableArray.Create(new PressureEdge("a", "zzz", 1));
        Action act = () => PressureFluxComputer.Compute(Snap(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|edge-references-missing-node");
    }

    [Fact]
    public void Refuses_Duplicate_Edge()
    {
        var bad = ImmutableArray.Create(
            new PressureEdge("a", "b", 1),
            new PressureEdge("a", "b", 2));
        Action act = () => PressureFluxComputer.Compute(Snap(), bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.flux|duplicate-edge");
    }

    [Fact]
    public void Tamper_Flux_Breaks_Verify()
    {
        var r = PressureFluxComputer.Compute(Snap(), Edges(), D, E, N);
        var t = r with { Fluxes = r.Fluxes.SetItem(0, r.Fluxes[0] with { FluxMicro = 0 }) };
        PressureFluxComputer.Verify(t, E, N).Should().BeFalse();
    }
}
