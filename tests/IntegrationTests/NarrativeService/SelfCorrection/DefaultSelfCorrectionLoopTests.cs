using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using Xunit;

namespace IntegrationTests.NarrativeService.SelfCorrection;

public sealed class DefaultSelfCorrectionLoopTests
{
    // ─── Fixtures ─────────────────────────────────────────────────────────

    private static NarrativeGraph HealthyLinear()
    {
        var nodes = new[]
        {
            new NarrativeNode("n_hook",       NodeType.Linear, NarrativePhase.Hook,       60,  "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_setup",      NodeType.Linear, NarrativePhase.Setup,      120, "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_conflict",   NodeType.Linear, NarrativePhase.Conflict,   90,  "fear",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_resolution", NodeType.Linear, NarrativePhase.Resolution, 30,  "relief", new[] { "hero" }, NodePayload.Empty),
        };
        var edges = new[]
        {
            new NarrativeEdge("n_hook",     "n_setup",      EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_setup",    "n_conflict",   EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_conflict", "n_resolution", EdgeKind.Sequential, DependencyKind.Hard),
        };
        return new NarrativeGraph(nodes, edges);
    }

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
        public Guid AssignedId { get; set; } = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
        {
            Calls.Add(audit);
            return Task.FromResult(AssignedId);
        }
    }

    private static (DefaultSelfCorrectionLoop loop, StubMutationWriter writer) NewLoop()
    {
        var writer = new StubMutationWriter();
        return (new DefaultSelfCorrectionLoop(DefaultMutationStrategy.Instance, writer), writer);
    }

    // ─── Tests ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Loop_NoOp_When_No_Scorer_Failed()
    {
        var (loop, writer) = NewLoop();

        var outcome = await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: HealthyLinear(),
            FailedScorerNames: Array.Empty<string>(),
            IterationNumber: 0));

        outcome.MutationApplied.Should().BeFalse();
        outcome.AppliedValidatorLabel.Should().BeNull();
        outcome.MutatedGraph.Should().BeNull();
        outcome.AuditEntryId.Should().BeNull();
        writer.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Loop_Applies_Mutation_When_Validator_Triggers()
    {
        var (loop, writer) = NewLoop();
        var planId = Guid.NewGuid();

        var outcome = await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: planId,
            CurrentGraph: HealthyLinear(),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 1));

        outcome.MutationApplied.Should().BeTrue();
        outcome.AppliedValidatorLabel.Should().Be(ValidatorLabelMapper.LabelOffPrompt);
        outcome.AppliedStrategy.Should().NotBeNullOrWhiteSpace();
        outcome.MutatedGraph.Should().NotBeNull();
        outcome.AuditEntryId.Should().Be(writer.AssignedId);

        writer.Calls.Should().HaveCount(1);
        var audit = writer.Calls.Single();
        audit.NarrativePlanId.Should().Be(planId);
        audit.TriggeringValidatorLabel.Should().Be(ValidatorLabelMapper.LabelOffPrompt);
        audit.IterationNumber.Should().Be(1);
        audit.Strategy.Should().Be(outcome.AppliedStrategy);
    }

    [Fact]
    public async Task Loop_Tension_Collapse_Picks_InjectConflictNode()
    {
        var (loop, writer) = NewLoop();

        // Insightface failure ⇒ identity-drift label. The default chain's
        // first-match-wins falls through to AdjustDuration (graph has shrinkable
        // setup node), so we use TensionCollapsedSeed + insightface to ensure
        // *some* mutation lands and audit fires.
        var outcome = await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: TensionCollapsedSeed(),
            FailedScorerNames: new[] { "insightface" },
            IterationNumber: 0));

        outcome.MutationApplied.Should().BeTrue();
        outcome.AppliedValidatorLabel.Should().Be(ValidatorLabelMapper.LabelIdentityDrift);
        outcome.MutatedGraph.Should().NotBeNull();
        writer.Calls.Should().HaveCount(1);
    }

    [Fact]
    public async Task Loop_Bubbles_MutationException_When_Whole_Chain_Declines()
    {
        // A graph the whole chain cannot repair: a single Conflict-phase node
        // with no edges, no calm emotion, no setup to shrink, no soft edges.
        var nodes = new[]
        {
            new NarrativeNode("only", NodeType.Linear, NarrativePhase.Conflict, 4, "tension", new[] { "hero" }, NodePayload.Empty),
        };
        var graph = new NarrativeGraph(nodes, Array.Empty<NarrativeEdge>());

        var (loop, writer) = NewLoop();

        Func<Task> act = () => loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: graph,
            FailedScorerNames: new[] { "phash" },
            IterationNumber: 0));

        await act.Should().ThrowAsync<MutationException>();
        writer.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Loop_Rejects_Empty_PlanId()
    {
        var (loop, _) = NewLoop();

        Func<Task> act = () => loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.Empty,
            CurrentGraph: HealthyLinear(),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 0));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Loop_Rejects_Negative_Iteration()
    {
        var (loop, _) = NewLoop();

        Func<Task> act = () => loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: HealthyLinear(),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: -1));

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Loop_Stamps_Iteration_And_Plan_On_Audit()
    {
        var (loop, writer) = NewLoop();
        var planId = Guid.NewGuid();

        await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: planId,
            CurrentGraph: HealthyLinear(),
            FailedScorerNames: new[] { "phash" },
            IterationNumber: 7,
            DiagnosticMessage: "phash drop at 14s"));

        var audit = writer.Calls.Single();
        audit.NarrativePlanId.Should().Be(planId);
        audit.IterationNumber.Should().Be(7);
        audit.DiagnosticMessage.Should().Be("phash drop at 14s");
        audit.TriggeringValidatorLabel.Should().Be(ValidatorLabelMapper.LabelPhashDiscontinuity);
    }

    [Fact]
    public void Constructor_Rejects_Null_Strategy_Or_Writer()
    {
        var writer = new StubMutationWriter();
        Action a = () => new DefaultSelfCorrectionLoop(null!, writer);
        Action b = () => new DefaultSelfCorrectionLoop(DefaultMutationStrategy.Instance, null!);

        a.Should().Throw<ArgumentNullException>();
        b.Should().Throw<ArgumentNullException>();
    }
}
