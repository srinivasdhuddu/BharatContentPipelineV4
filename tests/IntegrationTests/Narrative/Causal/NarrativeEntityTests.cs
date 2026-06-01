using System;
using FluentAssertions;
using SharedLibrary.Narrative.Causal;
using Xunit;

namespace IntegrationTests.Narrative.Causal;

/// <summary>BNOS Commit 16 — pins <see cref="NarrativeEntity"/>.</summary>
public sealed class NarrativeEntityTests
{
    [Fact]
    public void Create_Stamps_All_Fields()
    {
        var p = InfluenceProfile.Create(0.6, 0.5, 0.4, 0.7);
        var e = NarrativeEntity.Create("ent_storm", "Cyclone Vayu", EntityType.Nature, p);
        e.Id.Should().Be("ent_storm");
        e.Name.Should().Be("Cyclone Vayu");
        e.Type.Should().Be(EntityType.Nature);
        e.Profile.Should().Be(p);
    }

    [Theory]
    [InlineData("", "name")]
    [InlineData("   ", "name")]
    [InlineData(null, "name")]
    public void Create_Rejects_Blank_Id(string? id, string name)
    {
        Action act = () => NarrativeEntity.Create(id!, name, EntityType.Human, InfluenceProfile.Neutral);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_Rejects_Blank_Name()
    {
        Action act = () => NarrativeEntity.Create("ent_x", "  ", EntityType.Human, InfluenceProfile.Neutral);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_Rejects_Null_Profile()
    {
        Action act = () => NarrativeEntity.Create("ent_x", "X", EntityType.Human, null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
