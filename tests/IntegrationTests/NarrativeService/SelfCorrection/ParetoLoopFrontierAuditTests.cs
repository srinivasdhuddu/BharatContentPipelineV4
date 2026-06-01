using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.NarrativeService.SelfCorrection;

/// <summary>
/// BNOS Post-G5 — verifies <see cref="ParetoBoundedSelfCorrectionLoop"/> writes
/// the structured frontier JSON payload into <c>NarrativeMutationAudit.DiagnosticMessage</c>
/// so post-hoc analysis tools can replay the Pareto decision.
/// </summary>
public sealed class ParetoLoopFrontierAuditTests
{
    private sealed class CapturingWriter : INarrativeMutationWriter
    {
        public NarrativeMutationAudit? Last { get; private set; }
        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
        {
            Last = audit;
            return Task.FromResult(Guid.NewGuid());
        }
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

    [Fact]
    public async Task Audit_Diagnostic_Contains_Versioned_Frontier_Payload()
    {
        var writer = new CapturingWriter();
        var loop = new ParetoBoundedSelfCorrectionLoop(
            new DefaultGraphVariantGenerator(), DefaultMultiObjectiveScorer.Instance, writer);

        var outcome = await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: TensionCollapsedSeed(),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 1,
            CurrentTimeSeconds: 900,
            DiagnosticMessage: "clip dropped"));

        outcome.MutationApplied.Should().BeTrue();
        writer.Last.Should().NotBeNull();
        writer.Last!.DiagnosticMessage.Should().StartWith(FrontierAuditPayload.Prefix);

        FrontierAuditPayload.TryParse(writer.Last.DiagnosticMessage, out var payload, out var human)
            .Should().BeTrue();
        payload.Should().NotBeNull();
        payload!.winner.Should().Be(outcome.AppliedStrategy!);
        payload.frontier.Should().NotBeEmpty();
        human.Should().Be("clip dropped");
    }
}
