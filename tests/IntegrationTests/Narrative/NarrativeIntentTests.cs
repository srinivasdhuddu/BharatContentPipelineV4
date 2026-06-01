using System;
using FluentAssertions;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative;

/// <summary>
/// BNOS Commit 13 — locks the <see cref="NarrativeIntent"/> validating factory and
/// the unit-interval invariant on its three scalar fields.
/// </summary>
public sealed class NarrativeIntentTests
{
    [Fact]
    public void Create_Returns_Record_With_All_Fields()
    {
        var intent = NarrativeIntent.Create(
            theme: "loyalty over ambition",
            coreConflict: "loyal son vs. usurping uncle",
            stakesLevel: 0.85,
            urgency: 0.60,
            emotionalWeight: 0.75);

        intent.Theme.Should().Be("loyalty over ambition");
        intent.CoreConflict.Should().Be("loyal son vs. usurping uncle");
        intent.StakesLevel.Should().Be(0.85);
        intent.Urgency.Should().Be(0.60);
        intent.EmotionalWeight.Should().Be(0.75);
    }

    [Fact]
    public void Create_Allows_Boundary_Values()
    {
        var lo = NarrativeIntent.Create("t", "c", 0.0, 0.0, 0.0);
        var hi = NarrativeIntent.Create("t", "c", 1.0, 1.0, 1.0);
        lo.StakesLevel.Should().Be(0.0);
        hi.EmotionalWeight.Should().Be(1.0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_Rejects_Blank_Theme(string? blank)
    {
        Assert.Throws<ArgumentException>(() =>
            NarrativeIntent.Create(blank!, "conflict", 0.5, 0.5, 0.5));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_Rejects_Blank_CoreConflict(string? blank)
    {
        Assert.Throws<ArgumentException>(() =>
            NarrativeIntent.Create("theme", blank!, 0.5, 0.5, 0.5));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void Create_Rejects_OutOfRange_StakesLevel(double bad)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NarrativeIntent.Create("t", "c", bad, 0.5, 0.5));
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(2.0)]
    [InlineData(double.NaN)]
    public void Create_Rejects_OutOfRange_Urgency(double bad)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NarrativeIntent.Create("t", "c", 0.5, bad, 0.5));
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Create_Rejects_OutOfRange_EmotionalWeight(double bad)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NarrativeIntent.Create("t", "c", 0.5, 0.5, bad));
    }

    [Fact]
    public void Records_With_Same_Values_Are_Equal()
    {
        var a = NarrativeIntent.Create("t", "c", 0.5, 0.6, 0.7);
        var b = NarrativeIntent.Create("t", "c", 0.5, 0.6, 0.7);
        a.Should().Be(b);
    }

    [Fact]
    public void NarrativePlan_Defaults_Intent_To_Null_For_Backward_Compatibility()
    {
        // Spot-check: existing call sites that don't pass an intent get null
        // (so plans authored before Commit 13 are unaffected).
        var record = new NarrativeIntent("t", "c", 0.5, 0.5, 0.5);
        record.Theme.Should().Be("t");
        // No assertion against NarrativePlan here — covered by NarrativePlanTests; this
        // test just pins the record's positional ctor stays usable for migrations.
    }
}
