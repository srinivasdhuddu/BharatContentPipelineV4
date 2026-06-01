using System;
using FluentAssertions;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Commit 17 — pins <see cref="MultiObjectiveScore"/>.</summary>
public sealed class MultiObjectiveScoreTests
{
    [Fact]
    public void Zero_Is_All_Zero()
    {
        var z = MultiObjectiveScore.Zero;
        z.AudienceFit.Should().Be(0);
        z.IntentFit.Should().Be(0);
        z.MemoryClosure.Should().Be(0);
        z.NarrativeConsistency.Should().Be(0);
        z.CharacterArcCompleteness.Should().Be(0);
    }

    [Fact]
    public void Create_Stores_All_Five_Axes()
    {
        var s = MultiObjectiveScore.Create(0.1, 0.2, 0.3, 0.4, 0.5);
        s.AudienceFit.Should().Be(0.1);
        s.IntentFit.Should().Be(0.2);
        s.MemoryClosure.Should().Be(0.3);
        s.NarrativeConsistency.Should().Be(0.4);
        s.CharacterArcCompleteness.Should().Be(0.5);
    }

    [Theory]
    [InlineData(-0.01, 0.5, 0.5, 0.5, 0.5)]
    [InlineData(0.5, 1.01, 0.5, 0.5, 0.5)]
    [InlineData(0.5, 0.5, double.NaN, 0.5, 0.5)]
    public void Create_Rejects_Out_Of_Range(double a, double b, double c, double d, double e)
    {
        Action act = () => MultiObjectiveScore.Create(a, b, c, d, e);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Weighted_With_Default_Weights_Returns_Convex_Combination()
    {
        var s = MultiObjectiveScore.Create(1, 1, 1, 1, 1);
        s.Weighted(MultiObjectiveWeights.Default).Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Dominates_Strict_When_All_Ge_And_One_Strict_Gt()
    {
        var a = MultiObjectiveScore.Create(0.5, 0.5, 0.5, 0.5, 0.5);
        var b = MultiObjectiveScore.Create(0.5, 0.5, 0.5, 0.5, 0.6);
        b.Dominates(a).Should().BeTrue();
        a.Dominates(b).Should().BeFalse();
    }

    [Fact]
    public void Dominates_False_When_Equal()
    {
        var a = MultiObjectiveScore.Create(0.5, 0.5, 0.5, 0.5, 0.5);
        a.Dominates(a).Should().BeFalse();
    }

    [Fact]
    public void Dominates_False_When_Mixed()
    {
        var a = MultiObjectiveScore.Create(0.6, 0.4, 0.5, 0.5, 0.5);
        var b = MultiObjectiveScore.Create(0.4, 0.6, 0.5, 0.5, 0.5);
        a.Dominates(b).Should().BeFalse();
        b.Dominates(a).Should().BeFalse();
    }
}
