using FluentAssertions;
using SharedLibrary.Narrative.Seeds;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative;

public sealed class NarrativeSeedsTests
{
    [Fact]
    public void FishermanStorm_BuildsAValidGraph()
    {
        var graph = FishermanStormSeed.Build();
        graph.Nodes.Should().HaveCount(5);
        graph.Edges.Should().HaveCount(4);
        graph.Roots.Should().ContainSingle(n => n.Id == "setup_dawn");
    }

    [Fact]
    public void FishermanStormCollapsed_DropsConflictNode()
    {
        var graph = FishermanStormSeed.BuildCollapsed();
        graph.Nodes.Select(n => n.Id).Should().NotContain("conflict_storm");
        graph.Nodes.Should().HaveCount(4);
    }

    // P-CLEAN S6: BhagavadGitaSeed (and its BhagavadGita_BuildsThreeNodesWith…
    // + Seeds_ProduceMonotonicallyAdvancingTimelines tests) moved to
    // DustForTheCinemaOS/CharacterBranches/. The FishermanStorm coverage above
    // remains as the non-POC narrative-seed verification.
}
