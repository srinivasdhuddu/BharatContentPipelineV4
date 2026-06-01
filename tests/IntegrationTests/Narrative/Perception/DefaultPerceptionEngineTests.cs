using FluentAssertions;
using SharedLibrary.Narrative.Perception;
using SharedLibrary.Narrative.Seeds;
using Xunit;

namespace IntegrationTests.Narrative.Perception;

/// <summary>BNOS Phase I §2 — end-to-end pin of the renamed-NCE engine.</summary>
public sealed class DefaultPerceptionEngineTests
{
    [Fact]
    public void Locked_Name_Is_Stable()
    {
        DefaultPerceptionEngine.Instance.Name.Should().Be("perception-default-v1");
    }

    [Fact]
    public void Empty_Graph_Returns_Zero_Trace()
    {
        var graph = new SharedLibrary.Narrative.Graph.NarrativeGraph(
            System.Array.Empty<SharedLibrary.Narrative.Graph.NarrativeNode>(),
            System.Array.Empty<SharedLibrary.Narrative.Graph.NarrativeEdge>());

        var trace = DefaultPerceptionEngine.Instance.Observe(graph);
        trace.Should().Be(PerceptionTrace.Zero);
    }

    [Fact]
    public void All_Trace_Scalars_In_Unit_Interval()
    {
        var trace = DefaultPerceptionEngine.Instance.Observe(FishermanStormSeed.Build());

        trace.Surprise.Should().BeInRange(0d, 1d);
        trace.Coherence.Should().BeInRange(0d, 1d);
        trace.ExpectationStability.Should().BeInRange(0d, 1d);
        trace.MeaningDensity.Should().BeInRange(0d, 1d);
    }

    [Fact]
    public void Surprise_And_Coherence_Are_Complementary()
    {
        var trace = DefaultPerceptionEngine.Instance.Observe(FishermanStormSeed.Build());
        (trace.Surprise + trace.Coherence).Should().BeApproximately(1d, 1e-9);
    }

    [Fact]
    public void Engine_Distinguishes_Canonical_From_Collapsed_Seed()
    {
        var canonical = DefaultPerceptionEngine.Instance.Observe(FishermanStormSeed.Build());
        var collapsed = DefaultPerceptionEngine.Instance.Observe(FishermanStormSeed.BuildCollapsed());

        // The two seeds differ structurally; the engine MUST produce a
        // distinguishable trace (otherwise it adds no information).
        var same = canonical.Surprise            == collapsed.Surprise
                && canonical.Coherence           == collapsed.Coherence
                && canonical.ExpectationStability == collapsed.ExpectationStability
                && canonical.MeaningDensity      == collapsed.MeaningDensity;
        same.Should().BeFalse();
    }

    [Fact]
    public void Ledger_Has_NMinus1_Entries_For_NonEmpty_Graph()
    {
        var graph = FishermanStormSeed.Build();
        var trace = DefaultPerceptionEngine.Instance.Observe(graph);
        trace.Ledger.Count.Should().Be(graph.Nodes.Count - 1);
        trace.Curve.Count.Should().Be(trace.Ledger.Count);
    }

    [Fact]
    public void Observe_Is_Deterministic_Across_Runs()
    {
        var graph = FishermanStormSeed.Build();
        var a = DefaultPerceptionEngine.Instance.Observe(graph);
        var b = DefaultPerceptionEngine.Instance.Observe(graph);

        a.Surprise.Should().Be(b.Surprise);
        a.Coherence.Should().Be(b.Coherence);
        a.ExpectationStability.Should().Be(b.ExpectationStability);
        a.MeaningDensity.Should().Be(b.MeaningDensity);
    }
}
