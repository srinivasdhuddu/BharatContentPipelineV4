// E10.M3 — Matrix cell receipt.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.Matrix221.V1.Receipt;
using Xunit;

namespace IntegrationTests.Matrix221;

[Trait("Phase", "Real-Matrix-M3")]
public sealed class MatrixCellReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static MatrixCell SignedCell() =>
        MatrixCellSigner.Sign(MatrixCellSigner.Assemble("story-01", "nat-te", 42L), D, E, N);

    [Fact]
    public void Assemble_Verifies()
    {
        var r = MatrixCellReceiptSigner.Assemble(SignedCell(), new byte[] { 1, 2, 3 }, true, D, E, N);
        MatrixCellReceiptSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(MatrixCellReceipt.SchemaTag);
        r.SelfCertPass.Should().BeTrue();
    }

    [Fact]
    public void Carries_Cell_And_Output_Hashes()
    {
        var cell = SignedCell();
        var r = MatrixCellReceiptSigner.Assemble(cell, new byte[] { 9, 9, 9 }, true, D, E, N);
        r.CellHashBlake2b.Should().Be(cell.CellHashBlake2b);
        r.OutputBytesHashBlake2b.Should().NotBeEmpty();
    }

    [Fact]
    public void Refuses_Unsigned_Cell()
    {
        var bad = MatrixCellSigner.Assemble("s", "t", 1L);
        Action a = () => MatrixCellReceiptSigner.Assemble(bad, new byte[] { 1 }, true, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.receipt|cell-unsigned");
    }

    [Fact]
    public void Refuses_Output_Bytes_Empty()
    {
        Action a = () => MatrixCellReceiptSigner.Assemble(SignedCell(), Array.Empty<byte>(), true, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.receipt|output-bytes-empty");
    }

    [Fact]
    public void Refuses_Self_Cert_Fail()
    {
        Action a = () => MatrixCellReceiptSigner.Assemble(SignedCell(), new byte[] { 1 }, false, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.receipt|self-cert-fail");
    }

    [Fact]
    public void Different_Output_Different_Receipt_Hash()
    {
        var cell = SignedCell();
        var a = MatrixCellReceiptSigner.Assemble(cell, new byte[] { 1 }, true, D, E, N);
        var b = MatrixCellReceiptSigner.Assemble(cell, new byte[] { 2 }, true, D, E, N);
        a.ReceiptHashBlake2b.Should().NotBe(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tamper_OutputHash_Breaks_Verify()
    {
        var r = MatrixCellReceiptSigner.Assemble(SignedCell(), new byte[] { 1 }, true, D, E, N);
        MatrixCellReceiptSigner.Verify(r with { OutputBytesHashBlake2b = "deadbeef" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_SelfCertPass_Breaks_Verify()
    {
        var r = MatrixCellReceiptSigner.Assemble(SignedCell(), new byte[] { 1 }, true, D, E, N);
        MatrixCellReceiptSigner.Verify(r with { SelfCertPass = false }, E, N).Should().BeFalse();
    }
}
