// E10.M5 — Matrix aggregate receipt.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Matrix221.V1.Aggregate;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Receipt;
using SharedLibrary.Intelligence.Matrix221.V1.Runner;
using Xunit;

namespace IntegrationTests.Matrix221;

[Trait("Phase", "Real-Matrix-M5")]
public sealed class MatrixAggregateReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<string> Stories() =>
        ImmutableArray.CreateRange(Enumerable.Range(1, 13).Select(i => $"story-{i:00}"));

    private static ImmutableArray<string> Nativities() =>
        ImmutableArray.CreateRange(Enumerable.Range(1, 17).Select(i => $"nat-{i:00}"));

    private static MatrixSeedBundle SignedBundle(long master = 1234L) =>
        MatrixSeedBundleSigner.Sign(
            MatrixSeedBundleSigner.Assemble(master, Stories(), Nativities()), D, E, N);

    private static (MatrixSeedBundle bundle, ImmutableArray<MatrixCellReceipt> receipts) Run(long master = 1234L)
    {
        var b = SignedBundle(master);
        return (b, MatrixRunner.RunAll(b, D, E, N));
    }

    [Fact]
    public void Assemble_Signs_And_Verifies()
    {
        var (b, r) = Run();
        var agg = MatrixAggregateReceiptSigner.Assemble(b, r, D, E, N);
        MatrixAggregateReceiptSigner.Verify(agg, E, N).Should().BeTrue();
        agg.Schema.Should().Be(MatrixAggregateReceipt.SchemaTag);
        agg.CellCount.Should().Be(221);
        agg.AllSelfCertPass.Should().BeTrue();
        agg.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
    }

    [Fact]
    public void Refuses_Default_Receipts()
    {
        var (b, _) = Run();
        Action a = () => MatrixAggregateReceiptSigner.Assemble(b, default, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.aggregate|receipts-default");
    }

    [Fact]
    public void Refuses_Empty_Receipts()
    {
        var (b, _) = Run();
        Action a = () => MatrixAggregateReceiptSigner.Assemble(b, ImmutableArray<MatrixCellReceipt>.Empty, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.aggregate|receipts-empty");
    }

    [Fact]
    public void Refuses_Count_Not_221()
    {
        var (b, r) = Run();
        Action a = () => MatrixAggregateReceiptSigner.Assemble(b, r.RemoveAt(0), D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.aggregate|count-not-221");
    }

    [Fact]
    public void Refuses_Unsigned_Receipt()
    {
        var (b, r) = Run();
        var tampered = r.SetItem(0, r[0] with { SignatureHex = "" });
        Action a = () => MatrixAggregateReceiptSigner.Assemble(b, tampered, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.aggregate|receipt-unsigned");
    }

    [Fact]
    public void Tamper_Cell_Count_Breaks_Verify()
    {
        var (b, r) = Run();
        var agg = MatrixAggregateReceiptSigner.Assemble(b, r, D, E, N);
        MatrixAggregateReceiptSigner.Verify(agg with { CellCount = 220 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Merkle_Breaks_Verify()
    {
        var (b, r) = Run();
        var agg = MatrixAggregateReceiptSigner.Assemble(b, r, D, E, N);
        var flipped = agg.ReceiptsMerkleHashBlake2b[0] == 'A' ? 'B' : 'A';
        var bad = agg with { ReceiptsMerkleHashBlake2b = flipped + agg.ReceiptsMerkleHashBlake2b[1..] };
        MatrixAggregateReceiptSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Merkle_Deterministic_Across_Runs()
    {
        var (b1, r1) = Run();
        var (_, r2) = Run();
        var a1 = MatrixAggregateReceiptSigner.Assemble(b1, r1, D, E, N);
        var a2 = MatrixAggregateReceiptSigner.Assemble(b1, r2, D, E, N);
        a1.ReceiptsMerkleHashBlake2b.Should().Be(a2.ReceiptsMerkleHashBlake2b);
        a1.AggregateHashBlake2b.Should().Be(a2.AggregateHashBlake2b);
    }

    [Fact]
    public void Different_Master_Different_Aggregate()
    {
        var (b1, r1) = Run(1L);
        var (b2, r2) = Run(2L);
        var a1 = MatrixAggregateReceiptSigner.Assemble(b1, r1, D, E, N);
        var a2 = MatrixAggregateReceiptSigner.Assemble(b2, r2, D, E, N);
        a1.AggregateHashBlake2b.Should().NotBe(a2.AggregateHashBlake2b);
    }
}
