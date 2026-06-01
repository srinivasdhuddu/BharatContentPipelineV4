using System;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Commit 17 — pins <see cref="DefaultGraphVariantGenerator"/>.</summary>
public sealed class DefaultGraphVariantGeneratorTests
{
    private static NarrativeGraph TensionCollapsedSeed()
    {
        var nodes = new[]
        {
            new NarrativeNode("n_hook",       NodeType.Linear, NarrativePhase.Hook,       60,  "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_setup",      NodeType.Linear, NarrativePhase.Setup,      120, "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_resolution", NodeType.Linear, NarrativePhase.Resolution, 30,  "relief", new[] { "hero" }, NodePayload.Empty),
        };
        var edges = new[]
        {
            new NarrativeEdge("n_hook",  "n_setup",      EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_setup", "n_resolution", EdgeKind.Sequential, DependencyKind.Hard),
        };
        return new NarrativeGraph(nodes, edges);
    }

    private static MutationContext TensionCollapse() =>
        new(ValidatorLabel: "tension-collapse",
            CurrentTimeSeconds: 900,
            TargetNodeId: null,
            DiagnosticMessage: "Mid-story tension collapse");

    [Fact]
    public void Generator_Produces_At_Least_One_Variant_For_Tension_Collapse()
    {
        var gen = new DefaultGraphVariantGenerator();
        var variants = gen.Generate(TensionCollapsedSeed(), TensionCollapse(), 5);
        variants.Should().NotBeEmpty();
    }

    [Fact]
    public void Generator_Caps_Variants_At_MaxVariants()
    {
        var gen = new DefaultGraphVariantGenerator();
        var variants = gen.Generate(TensionCollapsedSeed(), TensionCollapse(), maxVariants: 1);
        variants.Should().HaveCount(1);
    }

    [Fact]
    public void Generator_Variants_Carry_Mutator_Label()
    {
        var gen = new DefaultGraphVariantGenerator();
        var variants = gen.Generate(TensionCollapsedSeed(), TensionCollapse(), 5);
        variants.Should().OnlyContain(v => !string.IsNullOrWhiteSpace(v.MutatorLabel) && v.Graph != null);
    }

    [Fact]
    public void Generator_Rejects_Non_Positive_MaxVariants()
    {
        var gen = new DefaultGraphVariantGenerator();
        Action act = () => gen.Generate(TensionCollapsedSeed(), TensionCollapse(), maxVariants: 0);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Generator_Is_Deterministic_Across_Repeats()
    {
        var gen = new DefaultGraphVariantGenerator();
        var a = gen.Generate(TensionCollapsedSeed(), TensionCollapse(), 5);
        var b = gen.Generate(TensionCollapsedSeed(), TensionCollapse(), 5);
        a.Count.Should().Be(b.Count);
        for (int i = 0; i < a.Count; i++)
            a[i].MutatorLabel.Should().Be(b[i].MutatorLabel);
    }
}
