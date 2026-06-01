// E10.M1 — Matrix 221 cell primitive (AXIS-FIX 2026-05-12).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using Xunit;

namespace IntegrationTests.Matrix221;

[Trait("Phase", "Real-Matrix-M1")]
public sealed class MatrixCellTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static MatrixCell Signed() =>
        MatrixCellSigner.Sign(MatrixCellSigner.Assemble("story-01", "nat-te", 42L), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var c = Signed();
        MatrixCellSigner.Verify(c, E, N).Should().BeTrue();
        c.Schema.Should().Be(MatrixCell.SchemaTag);
    }

    [Fact]
    public void Refuses_Story_Empty()
    {
        Action a = () => MatrixCellSigner.Assemble("", "nat-te", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.cell|story-axis-empty");
    }

    [Fact]
    public void Refuses_Nativity_Empty()
    {
        Action a = () => MatrixCellSigner.Assemble("s", "", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.cell|nativity-axis-empty");
    }

    [Fact]
    public void Refuses_Seed_NonPositive()
    {
        Action a = () => MatrixCellSigner.Assemble("s", "n", 0L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.cell|seed-non-positive");
    }

    [Fact]
    public void Different_Story_Different_Hash()
    {
        var a = Signed();
        var b = MatrixCellSigner.Sign(MatrixCellSigner.Assemble("story-02", "nat-te", 42L), D, E, N);
        a.CellHashBlake2b.Should().NotBe(b.CellHashBlake2b);
    }

    [Fact]
    public void Different_Nativity_Different_Hash()
    {
        var a = Signed();
        var b = MatrixCellSigner.Sign(MatrixCellSigner.Assemble("story-01", "nat-ta", 42L), D, E, N);
        a.CellHashBlake2b.Should().NotBe(b.CellHashBlake2b);
    }

    [Fact]
    public void Tamper_Seed_Breaks_Verify()
    {
        var c = Signed();
        MatrixCellSigner.Verify(c with { SeedMicro = c.SeedMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var c = Signed();
        MatrixCellSigner.Verify(c with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
