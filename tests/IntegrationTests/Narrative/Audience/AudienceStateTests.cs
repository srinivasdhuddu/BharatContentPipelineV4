using System;
using FluentAssertions;
using SharedLibrary.Narrative.Audience;
using Xunit;

namespace IntegrationTests.Narrative.Audience;

/// <summary>BNOS Commit 14 — pins the <see cref="AudienceState"/> value-type contract.</summary>
public sealed class AudienceStateTests
{
    [Fact]
    public void Initial_Is_Locked()
    {
        var s = AudienceState.Initial;
        s.Engagement.Should().Be(0.55);
        s.EmotionalResonance.Should().Be(0.30);
        s.CognitiveLoad.Should().Be(0.20);
        s.Fatigue.Should().Be(0.0);
    }

    [Theory]
    [InlineData(-0.1, 0.5, 0.5, 0.5)]
    [InlineData(1.5, 0.5, 0.5, 0.5)]
    [InlineData(0.5, double.NaN, 0.5, 0.5)]
    [InlineData(0.5, 0.5, -0.01, 0.5)]
    [InlineData(0.5, 0.5, 0.5, 1.0001)]
    public void Create_Rejects_Out_Of_Range(double e, double r, double c, double f)
    {
        Action act = () => AudienceState.Create(e, r, c, f);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Clamped_Pulls_Into_Unit_Interval()
    {
        var s = new AudienceState(1.5, -0.2, double.NaN, 2.0).Clamped();
        s.Engagement.Should().Be(1.0);
        s.EmotionalResonance.Should().Be(0.0);
        s.CognitiveLoad.Should().Be(0.0);
        s.Fatigue.Should().Be(1.0);
    }

    [Fact]
    public void Equality_Is_By_Value()
    {
        AudienceState.Create(0.5, 0.5, 0.5, 0.5)
            .Should().Be(AudienceState.Create(0.5, 0.5, 0.5, 0.5));
    }
}
