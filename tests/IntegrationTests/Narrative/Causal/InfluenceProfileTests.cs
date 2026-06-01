using System;
using FluentAssertions;
using SharedLibrary.Narrative.Causal;
using Xunit;

namespace IntegrationTests.Narrative.Causal;

/// <summary>BNOS Commit 16 — pins <see cref="InfluenceProfile"/>.</summary>
public sealed class InfluenceProfileTests
{
    [Fact]
    public void Neutral_Is_Half_On_Every_Axis()
    {
        InfluenceProfile.Neutral.Energy.Should().Be(0.5);
        InfluenceProfile.Neutral.Stability.Should().Be(0.5);
        InfluenceProfile.Neutral.Aggression.Should().Be(0.5);
        InfluenceProfile.Neutral.Reactivity.Should().Be(0.5);
    }

    [Fact]
    public void Create_Stores_All_Four_Axes()
    {
        var p = InfluenceProfile.Create(0.1, 0.2, 0.3, 0.4);
        p.Energy.Should().Be(0.1);
        p.Stability.Should().Be(0.2);
        p.Aggression.Should().Be(0.3);
        p.Reactivity.Should().Be(0.4);
    }

    [Theory]
    [InlineData(-0.01, 0.5, 0.5, 0.5)]
    [InlineData(0.5, 1.01, 0.5, 0.5)]
    [InlineData(0.5, 0.5, double.NaN, 0.5)]
    [InlineData(0.5, 0.5, 0.5, 2.0)]
    public void Create_Rejects_Out_Of_Unit_Interval(double e, double s, double a, double r)
    {
        Action act = () => InfluenceProfile.Create(e, s, a, r);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Clamped_Pulls_Values_Back_Into_Unit_Interval()
    {
        var p = new InfluenceProfile(Energy: 1.5, Stability: -0.2, Aggression: 0.5, Reactivity: 2.0).Clamped();
        p.Energy.Should().Be(1.0);
        p.Stability.Should().Be(0.0);
        p.Aggression.Should().Be(0.5);
        p.Reactivity.Should().Be(1.0);
    }

    [Fact]
    public void Records_Are_Equal_By_Value()
    {
        var a = InfluenceProfile.Create(0.1, 0.2, 0.3, 0.4);
        var b = InfluenceProfile.Create(0.1, 0.2, 0.3, 0.4);
        a.Should().Be(b);
    }
}
