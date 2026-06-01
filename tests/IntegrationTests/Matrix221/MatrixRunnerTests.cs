// E10.M4 — Matrix runner.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.Matrix221.V1.Receipt;
using SharedLibrary.Intelligence.Matrix221.V1.Runner;
using Xunit;

namespace IntegrationTests.Matrix221;

[Trait("Phase", "Real-Matrix-M4")]
public sealed class MatrixRunnerTests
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

    [Fact]
    public void RunAll_Produces_221_Signed_Receipts()
    {
        var receipts = MatrixRunner.RunAll(SignedBundle(), D, E, N);
        receipts.Length.Should().Be(MatrixSeedBundle.RequiredCellCount);
        receipts.All(r => MatrixCellReceiptSigner.Verify(r, E, N)).Should().BeTrue();
    }

    [Fact]
    public void RunAll_All_SelfCertPass_True()
    {
        var receipts = MatrixRunner.RunAll(SignedBundle(), D, E, N);
        receipts.All(r => r.SelfCertPass).Should().BeTrue();
    }

    [Fact]
    public void RunAll_Deterministic_Across_Two_Calls()
    {
        var a = MatrixRunner.RunAll(SignedBundle(), D, E, N);
        var b = MatrixRunner.RunAll(SignedBundle(), D, E, N);
        for (var i = 0; i < a.Length; i++)
        {
            a[i].ReceiptHashBlake2b.Should().Be(b[i].ReceiptHashBlake2b);
            a[i].OutputBytesHashBlake2b.Should().Be(b[i].OutputBytesHashBlake2b);
            a[i].SignatureHex.Should().Be(b[i].SignatureHex);
        }
    }

    [Fact]
    public void RunAll_Receipts_Cover_All_Cells_Distinct()
    {
        var bundle = SignedBundle();
        var cells = MatrixSeedBundleExpander.Expand(bundle, D, E, N);
        var receipts = MatrixRunner.RunAll(bundle, D, E, N);
        var cellHashSet = cells.Select(c => c.CellHashBlake2b).ToHashSet();
        receipts.Select(r => r.CellHashBlake2b).All(h => cellHashSet.Contains(h)).Should().BeTrue();
        receipts.Select(r => r.ReceiptHashBlake2b).Distinct().Should().HaveCount(221);
    }

    [Fact]
    public void RunAll_OutputHashes_Distinct_Per_Cell()
    {
        var receipts = MatrixRunner.RunAll(SignedBundle(), D, E, N);
        receipts.Select(r => r.OutputBytesHashBlake2b).Distinct().Should().HaveCount(221);
    }

    [Fact]
    public void Different_Master_Seed_Different_Receipts()
    {
        var a = MatrixRunner.RunAll(SignedBundle(1L), D, E, N);
        var b = MatrixRunner.RunAll(SignedBundle(2L), D, E, N);
        a.Zip(b, (x, y) => x.ReceiptHashBlake2b == y.ReceiptHashBlake2b).All(eq => eq).Should().BeFalse();
    }

    [Fact]
    public void RunAll_Refuses_Unsigned_Bundle()
    {
        var unsigned = MatrixSeedBundleSigner.Assemble(1L, Stories(), Nativities());
        Action a = () => MatrixRunner.RunAll(unsigned, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.runner|bundle-unsigned");
    }

    [Fact]
    public void FixtureOutputBytes_Is_32_Bytes_Blake2b()
    {
        var bytes = MatrixRunner.FixtureOutputBytes(42L, "story-01", "nat-te");
        bytes.Length.Should().Be(32);
    }
}
