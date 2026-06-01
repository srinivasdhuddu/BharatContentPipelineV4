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

/// <summary>
/// BNOS Post-G5 — verifies <see cref="ParetoBoundedSelfCorrectionLoop"/> emits
/// telemetry **before** writing the audit, so a writer fault does not skew
/// the rolling counters.
/// </summary>
[Collection(nameof(IntegrationTests.Narrative.Multiverse.MultiverseTelemetryTestCollection))]
public sealed class ParetoLoopTelemetryTests
{
    public ParetoLoopTelemetryTests() => MultiverseTelemetry.ResetForTests();

    private sealed class StubWriter : INarrativeMutationWriter
    {
        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
            => Task.FromResult(Guid.NewGuid());
    }

    private sealed class FaultingWriter : INarrativeMutationWriter
    {
        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
            => Task.FromException<Guid>(new InvalidOperationException("audit-store down"));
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

    private static SelfCorrectionRequest Req(NarrativeGraph g) =>
        new(NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: g,
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 1,
            CurrentTimeSeconds: 900);

    [Fact]
    public async Task Successful_Apply_Increments_Snapshot_Counts()
    {
        var loop = new ParetoBoundedSelfCorrectionLoop(
            new DefaultGraphVariantGenerator(), DefaultMultiObjectiveScorer.Instance, new StubWriter());

        var outcome = await loop.CorrectAsync(Req(TensionCollapsedSeed()));
        outcome.MutationApplied.Should().BeTrue();

        var snap = MultiverseTelemetry.Snapshot();
        snap.Invocations.Should().Be(1);
        snap.VariantsGenerated.Should().BeGreaterThan(0);
        snap.FrontierTotal.Should().BeGreaterThan(0);
        snap.WinsByMutator.Should().ContainKey(outcome.AppliedStrategy!);
        snap.AverageWinnerWeightedScore.Should().BeInRange(0.0, 1.0);
    }

    [Fact]
    public async Task Telemetry_Emitted_Even_When_Writer_Faults()
    {
        var loop = new ParetoBoundedSelfCorrectionLoop(
            new DefaultGraphVariantGenerator(), DefaultMultiObjectiveScorer.Instance, new FaultingWriter());

        await Assert.ThrowsAsync<InvalidOperationException>(() => loop.CorrectAsync(Req(TensionCollapsedSeed())));

        // Telemetry was recorded **before** the failed write.
        MultiverseTelemetry.Snapshot().Invocations.Should().Be(1);
    }
}
