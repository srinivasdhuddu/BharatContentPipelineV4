using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.NarrativeService.SelfCorrection;

/// <summary>BNOS Commit 17 — pins <see cref="ParetoBoundedSelfCorrectionLoop"/>.</summary>
public sealed class ParetoBoundedSelfCorrectionLoopTests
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

    private sealed class StubMutationWriter : INarrativeMutationWriter
    {
        public ConcurrentBag<NarrativeMutationAudit> Calls { get; } = new();
        public Guid AssignedId { get; set; } = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
        {
            Calls.Add(audit);
            return Task.FromResult(AssignedId);
        }
    }

    private static (ParetoBoundedSelfCorrectionLoop loop, StubMutationWriter writer) NewLoop()
    {
        var writer = new StubMutationWriter();
        var loop = new ParetoBoundedSelfCorrectionLoop(
            new DefaultGraphVariantGenerator(),
            DefaultMultiObjectiveScorer.Instance,
            writer);
        return (loop, writer);
    }

    [Fact]
    public async Task Loop_NoOp_When_No_Scorer_Failed()
    {
        var (loop, writer) = NewLoop();
        var outcome = await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: TensionCollapsedSeed(),
            FailedScorerNames: Array.Empty<string>(),
            IterationNumber: 0));
        outcome.MutationApplied.Should().BeFalse();
        writer.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Loop_Applies_Pareto_Winner_For_Tension_Collapse()
    {
        var (loop, writer) = NewLoop();
        var planId = Guid.NewGuid();
        var outcome = await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: planId,
            CurrentGraph: TensionCollapsedSeed(),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 1,
            CurrentTimeSeconds: 900));

        outcome.MutationApplied.Should().BeTrue();
        outcome.AppliedValidatorLabel.Should().NotBeNullOrEmpty();
        outcome.AppliedStrategy.Should().NotBeNullOrEmpty();
        outcome.MutatedGraph.Should().NotBeNull();
        outcome.AuditEntryId.Should().Be(writer.AssignedId);
        outcome.Description.Should().StartWith("pareto:");
        writer.Calls.Should().HaveCount(1);
    }

    [Fact]
    public void Ctor_Null_Guards()
    {
        var writer = new StubMutationWriter();
        Action a = () => new ParetoBoundedSelfCorrectionLoop(null!, DefaultMultiObjectiveScorer.Instance, writer);
        Action b = () => new ParetoBoundedSelfCorrectionLoop(new DefaultGraphVariantGenerator(), null!, writer);
        Action c = () => new ParetoBoundedSelfCorrectionLoop(new DefaultGraphVariantGenerator(), DefaultMultiObjectiveScorer.Instance, null!);
        a.Should().Throw<ArgumentNullException>();
        b.Should().Throw<ArgumentNullException>();
        c.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Ctor_Rejects_Non_Positive_MaxVariants()
    {
        var writer = new StubMutationWriter();
        Action act = () => new ParetoBoundedSelfCorrectionLoop(
            new DefaultGraphVariantGenerator(), DefaultMultiObjectiveScorer.Instance, writer,
            weights: null, maxVariants: 0);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
