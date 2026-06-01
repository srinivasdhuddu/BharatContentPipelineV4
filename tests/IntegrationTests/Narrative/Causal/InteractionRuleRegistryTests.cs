using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Causal;
using Xunit;

namespace IntegrationTests.Narrative.Causal;

/// <summary>BNOS Commit 16 — pins the locked default <see cref="DefaultInteractionRuleRegistry"/>.</summary>
public sealed class InteractionRuleRegistryTests
{
    [Fact]
    public void Defaults_Are_Locked_Order()
    {
        var r = new DefaultInteractionRuleRegistry();
        r.Rules.Select(x => x.Name).ToArray().Should().BeEquivalentTo(
            new[]
            {
                "nature-rattles-human",
                "nature-spooks-animal",
                "human-pressures-human",
                "human-charges-material",
                "material-startles-human",
                "animal-alerts-human"
            },
            opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void Defaults_Cover_All_Source_Types()
    {
        var r = new DefaultInteractionRuleRegistry();
        var sources = r.Rules.Select(x => x.SourceType).Distinct().ToArray();
        sources.Should().Contain(EntityType.Nature);
        sources.Should().Contain(EntityType.Human);
        sources.Should().Contain(EntityType.Animal);
        sources.Should().Contain(EntityType.Material);
    }

    [Fact]
    public void Every_Rule_Has_A_Threshold_In_Unit_Interval()
    {
        var r = new DefaultInteractionRuleRegistry();
        r.Rules.Should().OnlyContain(x => x.MinSourceEnergy >= 0.0 && x.MinSourceEnergy <= 1.0);
    }

    [Fact]
    public void Create_Rejects_Threshold_Out_Of_Range()
    {
        FluentActions.Invoking(() => InteractionRule.Create(
                "x", EntityType.Human, EntityType.Human, 1.5, InteractionEffect.Zero))
            .Should().Throw<System.ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_Rejects_Blank_Name()
    {
        FluentActions.Invoking(() => InteractionRule.Create(
                "  ", EntityType.Human, EntityType.Human, 0.5, InteractionEffect.Zero))
            .Should().Throw<System.ArgumentException>();
    }
}
