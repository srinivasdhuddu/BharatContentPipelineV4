// E13.T1 — Pressure field snapshot v1 (KAN-256).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Thermo.V1.Field;
using Xunit;

namespace IntegrationTests.Thermo;

[Trait("Phase", "Real-Thermo-T1")]
public sealed class PressureFieldSnapshotTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<PressureCell> ThreeCells() => ImmutableArray.Create(
        new PressureCell("n0", 1_000_000L, "shanta", 2_000_000L),
        new PressureCell("n1",   500_000L, "veera",  1_500_000L),
        new PressureCell("n2",   250_000L, "karuna", 1_000_000L));

    private static PressureFieldSnapshot SignedSnap(int step = 0) =>
        PressureFieldSnapshotSigner.Sign(
            PressureFieldSnapshotSigner.Assemble("r-01", step, ThreeCells()), D, E, N);

    [Fact]
    public void Signed_Snapshot_Verifies()
    {
        var s = SignedSnap();
        PressureFieldSnapshotSigner.Verify(s, E, N).Should().BeTrue();
        s.Schema.Should().Be(PressureFieldSnapshot.SchemaTag);
    }

    [Fact]
    public void Refuses_Run_Id_Empty()
    {
        Action act = () => PressureFieldSnapshotSigner.Assemble("", 0, ThreeCells());
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|run-id-empty");
    }

    [Fact]
    public void Refuses_Step_Index_Negative()
    {
        Action act = () => PressureFieldSnapshotSigner.Assemble("r", -1, ThreeCells());
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|step-index-negative");
    }

    [Fact]
    public void Refuses_Cells_Default()
    {
        Action act = () => PressureFieldSnapshotSigner.Assemble("r", 0, default);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|cells-default");
    }

    [Fact]
    public void Refuses_Cells_Empty()
    {
        Action act = () => PressureFieldSnapshotSigner.Assemble("r", 0, ImmutableArray<PressureCell>.Empty);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|cells-empty");
    }

    [Fact]
    public void Refuses_Node_Id_Empty()
    {
        var bad = ImmutableArray.Create(new PressureCell("", 1, "x", 1));
        Action act = () => PressureFieldSnapshotSigner.Assemble("r", 0, bad);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|node-id-empty");
    }

    [Fact]
    public void Refuses_Rasa_Tag_Empty()
    {
        var bad = ImmutableArray.Create(new PressureCell("n0", 1, "", 1));
        Action act = () => PressureFieldSnapshotSigner.Assemble("r", 0, bad);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|rasa-tag-empty");
    }

    [Fact]
    public void Refuses_Capacity_Non_Positive()
    {
        var bad = ImmutableArray.Create(new PressureCell("n0", 1, "x", 0));
        Action act = () => PressureFieldSnapshotSigner.Assemble("r", 0, bad);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|capacity-non-positive");
    }

    [Fact]
    public void Refuses_Duplicate_Node_Id()
    {
        var bad = ImmutableArray.Create(
            new PressureCell("n0", 1, "x", 1),
            new PressureCell("n0", 2, "y", 2));
        Action act = () => PressureFieldSnapshotSigner.Assemble("r", 0, bad);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.thermo.field|duplicate-node-id");
    }

    [Fact]
    public void Tamper_PressureMicro_Breaks_Verify()
    {
        var s = SignedSnap();
        var tampered = s with { Cells = s.Cells.SetItem(0, s.Cells[0] with { PressureMicro = 999 }) };
        PressureFieldSnapshotSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Different_Step_Index_Different_Hash()
    {
        SignedSnap(0).FieldHashBlake2b.Should().NotBe(SignedSnap(1).FieldHashBlake2b);
    }

    [Fact]
    public void Verify_Rejects_Default_Cells_In_Snapshot()
    {
        var s = SignedSnap();
        PressureFieldSnapshotSigner.Verify(s with { Cells = default }, E, N).Should().BeFalse();
    }
}
