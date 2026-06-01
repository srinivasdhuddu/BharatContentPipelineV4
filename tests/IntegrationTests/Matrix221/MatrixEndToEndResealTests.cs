// E10.M6 — Matrix end-to-end reseal.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Matrix221.V1.Aggregate;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.Matrix221.V1.Receipt;
using SharedLibrary.Intelligence.Matrix221.V1.Runner;
using Xunit;

namespace IntegrationTests.Matrix221;

[Trait("Phase", "Real-Matrix-M6")]
public sealed class MatrixEndToEndResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<string> Stories() =>
        ImmutableArray.CreateRange(Enumerable.Range(1, 13).Select(i => $"story-{i:00}"));

    private static ImmutableArray<string> Nativities() =>
        ImmutableArray.CreateRange(Enumerable.Range(1, 17).Select(i => $"nat-{i:00}"));

    private static MatrixSeedBundle SignedBundle(long master = 9999L) =>
        MatrixSeedBundleSigner.Sign(
            MatrixSeedBundleSigner.Assemble(master, Stories(), Nativities()), D, E, N);

    private static (MatrixSeedBundle bundle, ImmutableArray<MatrixCellReceipt> receipts, MatrixAggregateReceipt agg) RunFull(long master = 9999L)
    {
        var b = SignedBundle(master);
        var r = MatrixRunner.RunAll(b, D, E, N);
        var a = MatrixAggregateReceiptSigner.Assemble(b, r, D, E, N);
        return (b, r, a);
    }

    [Fact]
    public void Two_Runs_Same_Seed_Produce_ByteEqual_Receipts()
    {
        var (_, r1, _) = RunFull();
        var (_, r2, _) = RunFull();
        r1.Length.Should().Be(221);
        for (var i = 0; i < r1.Length; i++)
        {
            r1[i].CellHashBlake2b.Should().Be(r2[i].CellHashBlake2b);
            r1[i].OutputBytesHashBlake2b.Should().Be(r2[i].OutputBytesHashBlake2b);
            r1[i].ReceiptHashBlake2b.Should().Be(r2[i].ReceiptHashBlake2b);
            r1[i].SignatureHex.Should().Be(r2[i].SignatureHex);
        }
    }

    [Fact]
    public void Two_Runs_Same_Seed_Equal_Aggregate()
    {
        var (_, _, a1) = RunFull();
        var (_, _, a2) = RunFull();
        a1.AggregateHashBlake2b.Should().Be(a2.AggregateHashBlake2b);
        a1.ReceiptsMerkleHashBlake2b.Should().Be(a2.ReceiptsMerkleHashBlake2b);
        a1.SignatureHex.Should().Be(a2.SignatureHex);
    }

    [Fact]
    public void Full_Chain_Verifies()
    {
        var (b, r, a) = RunFull();
        MatrixSeedBundleSigner.Verify(b, E, N).Should().BeTrue();
        r.All(x => MatrixCellReceiptSigner.Verify(x, E, N)).Should().BeTrue();
        MatrixAggregateReceiptSigner.Verify(a, E, N).Should().BeTrue();
    }

    [Fact]
    public void Tamper_Bundle_Breaks_Verify()
    {
        var (b, _, _) = RunFull();
        var bad = b with { MasterSeedMicro = b.MasterSeedMicro + 1 };
        MatrixSeedBundleSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Receipt_Breaks_Verify()
    {
        var (_, r, _) = RunFull();
        var bad = r[0] with { SelfCertPass = false };
        MatrixCellReceiptSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Aggregate_Breaks_Verify()
    {
        var (_, _, a) = RunFull();
        MatrixAggregateReceiptSigner.Verify(a with { AllSelfCertPass = false }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Different_Master_Seed_Different_Aggregate()
    {
        var (_, _, a1) = RunFull(1L);
        var (_, _, a2) = RunFull(2L);
        a1.AggregateHashBlake2b.Should().NotBe(a2.AggregateHashBlake2b);
    }
}
