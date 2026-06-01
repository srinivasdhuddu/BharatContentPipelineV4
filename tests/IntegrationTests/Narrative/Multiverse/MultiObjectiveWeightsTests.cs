using System;
using FluentAssertions;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Commit 17 — pins the locked default <see cref="MultiObjectiveWeights"/>.</summary>
public sealed class MultiObjectiveWeightsTests
{
    [Fact]
    public void Default_Weights_Are_Locked()
    {
        var w = MultiObjectiveWeights.Default;
        w.AudienceFit.Should().Be(0.25);
        w.IntentFit.Should().Be(0.25);
        w.MemoryClosure.Should().Be(0.20);
        w.NarrativeConsistency.Should().Be(0.15);
        w.CharacterArcCompleteness.Should().Be(0.15);
    }

    [Fact]
    public void Default_Weights_Sum_To_One()
    {
        MultiObjectiveWeights.Default.Sum().Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Create_Rejects_Out_Of_Range()
    {
        Action act = () => MultiObjectiveWeights.Create(-0.1, 0.5, 0.5, 0.5, 0.5);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
