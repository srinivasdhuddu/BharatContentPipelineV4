// E10.M2 — Matrix seed bundle (AXIS-FIX 2026-05-12: story=13, nativity=17).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using Xunit;

namespace IntegrationTests.Matrix221;

[Trait("Phase", "Real-Matrix-M2")]
public sealed class MatrixSeedBundleTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<string> Stories() =>
        ImmutableArray.CreateRange(Enumerable.Range(1, 13).Select(i => $"story-{i:00}"));

    private static ImmutableArray<string> Nativities() =>
        ImmutableArray.CreateRange(Enumerable.Range(1, 17).Select(i => $"nat-{i:00}"));

    private static MatrixSeedBundle Signed() =>
        MatrixSeedBundleSigner.Sign(
            MatrixSeedBundleSigner.Assemble(42L, Stories(), Nativities()), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var b = Signed();
        MatrixSeedBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.Schema.Should().Be(MatrixSeedBundle.SchemaTag);
    }

    [Fact]
    public void Refuses_Master_Seed_NonPositive()
    {
        Action a = () => MatrixSeedBundleSigner.Assemble(0L, Stories(), Nativities());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.bundle|master-seed-non-positive");
    }

    [Fact]
    public void Refuses_Story_Count_Not_13()
    {
        Action a = () => MatrixSeedBundleSigner.Assemble(1L, Stories().Take(12).ToImmutableArray(), Nativities());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.bundle|story-count-not-13");
    }

    [Fact]
    public void Refuses_Nativity_Count_Not_17()
    {
        Action a = () => MatrixSeedBundleSigner.Assemble(1L, Stories(), Nativities().Take(16).ToImmutableArray());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.bundle|nativity-count-not-17");
    }

    [Fact]
    public void Refuses_Story_Duplicate()
    {
        var s = Stories().SetItem(1, "story-01");
        Action a = () => MatrixSeedBundleSigner.Assemble(1L, s, Nativities());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.bundle|story-axis-duplicate");
    }

    [Fact]
    public void Refuses_Nativity_Duplicate()
    {
        var t = Nativities().SetItem(1, "nat-01");
        Action a = () => MatrixSeedBundleSigner.Assemble(1L, Stories(), t);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.bundle|nativity-axis-duplicate");
    }

    [Fact]
    public void Expand_Produces_221_Signed_Cells()
    {
        var b = Signed();
        var cells = MatrixSeedBundleExpander.Expand(b, D, E, N);
        cells.Length.Should().Be(MatrixSeedBundle.RequiredCellCount);
        cells.All(c => MatrixCellSigner.Verify(c, E, N)).Should().BeTrue();
        cells.Select(c => (c.StoryAxisTag, c.NativityAxisTag)).Distinct().Should().HaveCount(221);
    }

    [Fact]
    public void Expand_Deterministic_Across_Calls()
    {
        var b = Signed();
        var a = MatrixSeedBundleExpander.Expand(b, D, E, N);
        var c = MatrixSeedBundleExpander.Expand(b, D, E, N);
        for (var i = 0; i < a.Length; i++)
        {
            a[i].CellHashBlake2b.Should().Be(c[i].CellHashBlake2b);
            a[i].SignatureHex.Should().Be(c[i].SignatureHex);
            a[i].SeedMicro.Should().Be(c[i].SeedMicro);
        }
    }

    [Fact]
    public void Expand_Refuses_Unsigned_Bundle()
    {
        var unsigned = MatrixSeedBundleSigner.Assemble(1L, Stories(), Nativities());
        Action a = () => MatrixSeedBundleExpander.Expand(unsigned, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.matrix.221.bundle.expand|bundle-unsigned");
    }
}
