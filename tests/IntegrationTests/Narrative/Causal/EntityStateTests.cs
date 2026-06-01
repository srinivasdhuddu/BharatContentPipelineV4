using FluentAssertions;
using SharedLibrary.Narrative.Causal;
using Xunit;

namespace IntegrationTests.Narrative.Causal;

/// <summary>BNOS Commit 16 — pins <see cref="EntityState"/>.</summary>
public sealed class EntityStateTests
{
    [Fact]
    public void From_Mirrors_The_Profile()
    {
        var entity = NarrativeEntity.Create("ent_x", "X", EntityType.Human, InfluenceProfile.Create(0.1, 0.2, 0.3, 0.4));
        var s = EntityState.From(entity);
        s.EntityId.Should().Be("ent_x");
        s.Energy.Should().Be(0.1);
        s.Stability.Should().Be(0.2);
        s.Aggression.Should().Be(0.3);
        s.Reactivity.Should().Be(0.4);
    }

    [Fact]
    public void Clamped_Pulls_All_Axes_Into_Unit_Interval()
    {
        var s = new EntityState("e", 1.5, -0.1, 0.5, 2.0).Clamped();
        s.Energy.Should().Be(1.0);
        s.Stability.Should().Be(0.0);
        s.Aggression.Should().Be(0.5);
        s.Reactivity.Should().Be(1.0);
    }

    [Fact]
    public void InfluenceMagnitude_Is_Mean_Of_Four_Axes()
    {
        var s = new EntityState("e", 0.4, 0.6, 0.8, 0.2);
        s.InfluenceMagnitude().Should().BeApproximately((0.4 + 0.6 + 0.8 + 0.2) * 0.25, 1e-9);
    }

    [Fact]
    public void InfluenceMagnitude_Of_Zero_State_Is_Zero()
    {
        new EntityState("e", 0, 0, 0, 0).InfluenceMagnitude().Should().Be(0.0);
    }

    [Fact]
    public void InfluenceMagnitude_Of_Saturated_State_Is_One()
    {
        new EntityState("e", 1, 1, 1, 1).InfluenceMagnitude().Should().Be(1.0);
    }
}
