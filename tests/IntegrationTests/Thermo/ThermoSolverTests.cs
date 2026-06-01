// E13.T3 — Solver step (KAN-258).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using SharedLibrary.Intelligence.Thermo.V1.Flux;
using SharedLibrary.Intelligence.Thermo.V1.Solver;
using Xunit;

namespace IntegrationTests.Thermo;

[Trait("Phase", "Real-Thermo-T3")]
public sealed class ThermoSolverTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static PressureFieldSnapshot Snap(int step = 0)
    {
        var cells = ImmutableArray.Create(
            new PressureCell("a", 2_000_000L, "shanta", 1_000_000L),
            new PressureCell("b",   500_000L, "veera",  1_000_000L),
            new PressureCell("c", 1_000_000L, "karuna", 1_000_000L));
        return PressureFieldSnapshotSigner.Sign(
            PressureFieldSnapshotSigner.Assemble("r-01", step, cells), D, E, N);
    }

    private static ImmutableArray<PressureEdge> Edges() => ImmutableArray.Create(
        new PressureEdge("a", "b", 500_000L),
        new PressureEdge("b", "c", 250_000L));

    private static PressureFluxResult Flux(PressureFieldSnapshot s) =>
        PressureFluxComputer.Compute(s, Edges(), D, E, N);

    [Fact]
    public void Step_Produces_Verified_Receipt_And_Snapshot()
    {
        var s0 = Snap();
        var f0 = Flux(s0);
        var (s1, r) = ThermoSolver.Step(s0, f0, 1_000_000L, D, E, N);
        ThermoSolver.Verify(r, E, N).Should().BeTrue();
        PressureFieldSnapshotSigner.Verify(s1, E, N).Should().BeTrue();
        s1.StepIndex.Should().Be(1);
        r.FromStepIndex.Should().Be(0);
        r.ToStepIndex.Should().Be(1);
        r.SnapshotFromHashBlake2b.Should().Be(s0.FieldHashBlake2b);
        r.SnapshotToHashBlake2b.Should().Be(s1.FieldHashBlake2b);
        r.FluxResultHashBlake2b.Should().Be(f0.ResultHashBlake2b);
    }

    [Fact]
    public void Pressure_Conserves_Per_FVM_Math()
    {
        // a→b flux = +750_000, b→c flux = -125_000
        // a: netIn = -750_000 → dP = -750_000*1_000_000/1_000_000 = -750_000 → 1_250_000
        // b: netIn = +750_000 - (-125_000) = +875_000 → 500_000 + 875_000 = 1_375_000
        // c: netIn = -125_000 → 1_000_000 - 125_000 = 875_000
        var (s1, _) = ThermoSolver.Step(Snap(), Flux(Snap()), 1_000_000L, D, E, N);
        s1.Cells[0].PressureMicro.Should().Be(1_250_000L);
        s1.Cells[1].PressureMicro.Should().Be(1_375_000L);
        s1.Cells[2].PressureMicro.Should().Be(  875_000L);
    }

    [Fact]
    public void Determinism_Same_Inputs_Same_Hash()
    {
        var (s1a, _) = ThermoSolver.Step(Snap(), Flux(Snap()), 1_000_000L, D, E, N);
        var (s1b, _) = ThermoSolver.Step(Snap(), Flux(Snap()), 1_000_000L, D, E, N);
        s1a.FieldHashBlake2b.Should().Be(s1b.FieldHashBlake2b);
    }

    [Fact]
    public void Different_Dt_Different_Snapshot()
    {
        var (a, _) = ThermoSolver.Step(Snap(), Flux(Snap()), 1_000_000L, D, E, N);
        var (b, _) = ThermoSolver.Step(Snap(), Flux(Snap()), 2_000_000L, D, E, N);
        a.FieldHashBlake2b.Should().NotBe(b.FieldHashBlake2b);
    }

    [Fact]
    public void Refuses_Snapshot_Unsigned()
    {
        var s = Snap() with { SignatureHex = "" };
        var f = Flux(Snap());
        Action act = () => ThermoSolver.Step(s, f, 1_000_000L, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.solver|snapshot-unsigned");
    }

    [Fact]
    public void Refuses_Flux_Unsigned()
    {
        var s = Snap();
        var f = Flux(s) with { SignatureHex = "" };
        Action act = () => ThermoSolver.Step(s, f, 1_000_000L, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.solver|flux-unsigned");
    }

    [Fact]
    public void Refuses_Flux_Snapshot_Mismatch()
    {
        var s = Snap(0);
        var s2 = Snap(1); // different step → different hash
        var f = Flux(s2);
        Action act = () => ThermoSolver.Step(s, f, 1_000_000L, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.solver|flux-snapshot-mismatch");
    }

    [Fact]
    public void Refuses_Dt_Zero()
    {
        Action act = () => ThermoSolver.Step(Snap(), Flux(Snap()), 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.solver|dt-non-positive");
    }

    [Fact]
    public void Refuses_Dt_Negative()
    {
        Action act = () => ThermoSolver.Step(Snap(), Flux(Snap()), -1, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.solver|dt-non-positive");
    }

    [Fact]
    public void Tamper_Receipt_Breaks_Verify()
    {
        var (_, r) = ThermoSolver.Step(Snap(), Flux(Snap()), 1_000_000L, D, E, N);
        ThermoSolver.Verify(r with { DtMicro = 999 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Two_Step_Run_Chains_Hashes()
    {
        var s0 = Snap();
        var f0 = Flux(s0);
        var (s1, r1) = ThermoSolver.Step(s0, f0, 1_000_000L, D, E, N);
        var f1 = PressureFluxComputer.Compute(s1, Edges(), D, E, N);
        var (s2, r2) = ThermoSolver.Step(s1, f1, 1_000_000L, D, E, N);
        r2.FromStepIndex.Should().Be(1);
        r2.ToStepIndex.Should().Be(2);
        r2.SnapshotFromHashBlake2b.Should().Be(s1.FieldHashBlake2b);
        r2.SnapshotToHashBlake2b.Should().Be(s2.FieldHashBlake2b);
    }
}
