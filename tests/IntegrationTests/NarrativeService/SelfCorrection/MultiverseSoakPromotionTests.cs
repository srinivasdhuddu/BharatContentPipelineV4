using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Multiverse;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.NarrativeService.SelfCorrection;

/// <summary>
/// BNOS Phase I §H-1 — Multiverse Soak &amp; Promotion corpus harness.
///
/// <para>
/// Pins the four promotion invariants from ADR-0013 across a 50-plan
/// synthetic corpus of tension-collapsed graphs. If any of these four fails
/// on CI, the promotion claim from §G5 is invalidated and the operator
/// who landed the breaking change is responsible for either fixing the
/// invariant or proposing an ADR-0013 amendment.
/// </para>
/// <para>
/// Pure in-process: no Kestrel, no DB, no clock, no random — uses the same
/// DI block <c>Program.cs</c> takes. Telemetry-touching, so serialised
/// against <see cref="MultiverseTelemetryTestCollection"/>.
/// </para>
/// </summary>
[Collection(nameof(MultiverseTelemetryTestCollection))]
public sealed class MultiverseSoakPromotionTests
{
    private const int CorpusSize = 50;

    public MultiverseSoakPromotionTests() => MultiverseTelemetry.ResetForTests();

    private sealed class StubWriter : INarrativeMutationWriter
    {
        public ConcurrentQueue<NarrativeMutationAudit> Calls { get; } = new();
        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
        {
            Calls.Enqueue(audit);
            return Task.FromResult(Guid.NewGuid());
        }
    }

    private static IServiceProvider BuildProvider(StubWriter writer)
    {
        var services = new ServiceCollection();
        services.AddSingleton<INarrativeMutationStrategy>(DefaultMutationStrategy.Instance);
        services.AddSingleton<INarrativeMutationWriter>(writer);
        services.AddBharatSelfCorrection(new ConfigurationBuilder().Build()); // empty ⇒ default true
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Builds a deterministic, tension-collapsed corpus of <paramref name="size"/>
    /// plans. Plan IDs are stable v5-style derivations of the index so two
    /// independent runs produce byte-identical inputs.
    /// </summary>
    private static IReadOnlyList<SelfCorrectionRequest> BuildCorpus(int size)
    {
        var corpus = new List<SelfCorrectionRequest>(size);
        for (var i = 0; i < size; i++)
        {
            var nodes = new[]
            {
                new NarrativeNode($"n_hook_{i}",       NodeType.Linear, NarrativePhase.Hook,       60,  "calm",   new[] { "hero" }, NodePayload.Empty),
                new NarrativeNode($"n_setup_{i}",      NodeType.Linear, NarrativePhase.Setup,      120, "calm",   new[] { "hero" }, NodePayload.Empty),
                new NarrativeNode($"n_resolution_{i}", NodeType.Linear, NarrativePhase.Resolution, 30,  "relief", new[] { "hero" }, NodePayload.Empty),
            };
            var edges = new[]
            {
                new NarrativeEdge($"n_hook_{i}",  $"n_setup_{i}",      EdgeKind.Sequential, DependencyKind.Hard),
                new NarrativeEdge($"n_setup_{i}", $"n_resolution_{i}", EdgeKind.Sequential, DependencyKind.Hard),
            };
            var planId = new Guid(i + 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0);
            corpus.Add(new SelfCorrectionRequest(
                NarrativePlanId: planId,
                CurrentGraph: new NarrativeGraph(nodes, edges),
                FailedScorerNames: new[] { "clip" },
                IterationNumber: 1,
                CurrentTimeSeconds: 900));
        }
        return corpus;
    }

    [Fact]
    public async Task Invariant1_Every_Plan_Produces_A_Mutation()
    {
        // ADR-0013 invariant #1 — mutation rate = 100% on the soak corpus.
        var writer = new StubWriter();
        using var sp = (ServiceProvider)BuildProvider(writer);
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();

        var corpus = BuildCorpus(CorpusSize);
        var outcomes = new List<SelfCorrectionOutcome>(CorpusSize);
        foreach (var req in corpus)
            outcomes.Add(await loop.CorrectAsync(req));

        outcomes.Should().OnlyContain(o => o.MutationApplied,
            "ADR-0013 invariant #1 — mutation rate must be 100% across the soak corpus");
        outcomes.Should().HaveCount(CorpusSize);
        writer.Calls.Should().HaveCount(CorpusSize,
            "every mutation must produce exactly one audit row (single-writer / ADR-0010)");
    }

    [Fact]
    public async Task Invariant2_Frontier_Is_Always_NonEmpty()
    {
        // ADR-0013 invariant #2 — Pareto frontier is non-empty for every
        // soak plan. Inspected via the encoded FrontierAuditPayload in the
        // mutation description, which carries the frontier size.
        var writer = new StubWriter();
        using var sp = (ServiceProvider)BuildProvider(writer);
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();

        foreach (var req in BuildCorpus(CorpusSize))
        {
            var outcome = await loop.CorrectAsync(req);
            outcome.Description.Should().Contain("frontier=",
                "every Pareto outcome description must include a 'frontier=N/M' fragment");
            // 'frontier=2/4' style — extract the numerator and assert it ≥ 1.
            var fragment = outcome.Description.Split(' ').First(s => s.StartsWith("frontier=", StringComparison.Ordinal));
            var numerator = int.Parse(fragment.Substring("frontier=".Length).Split('/')[0]);
            numerator.Should().BeGreaterThanOrEqualTo(1,
                "ADR-0013 invariant #2 — frontier never collapses to zero on the soak corpus");
        }
    }

    [Fact]
    public async Task Invariant3_Telemetry_Counters_Match_Corpus()
    {
        // ADR-0013 invariant #3 — in-process snapshot reflects the corpus
        // exactly. Invocations equals corpus size; VariantsGenerated and
        // FrontierTotal sum is internally consistent with DroppedDominated.
        var writer = new StubWriter();
        using var sp = (ServiceProvider)BuildProvider(writer);
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();

        foreach (var req in BuildCorpus(CorpusSize))
            await loop.CorrectAsync(req);

        var snap = MultiverseTelemetry.Snapshot();
        snap.Invocations.Should().Be(CorpusSize, "ADR-0013 invariant #3 — Invocations == corpus size");
        snap.VariantsGenerated.Should().BeGreaterThanOrEqualTo(snap.FrontierTotal,
            "ADR-0013 invariant #3 — VariantsGenerated >= FrontierTotal");
        snap.DroppedDominated.Should().Be(snap.VariantsGenerated - snap.FrontierTotal,
            "ADR-0013 invariant #3 — DroppedDominated == VariantsGenerated - FrontierTotal");
        snap.WinsByMutator.Values.Sum().Should().Be(CorpusSize,
            "ADR-0013 invariant #3 — every invocation contributes exactly one win tally");
        snap.AverageWinnerWeightedScore.Should().BeInRange(0.0, 1.0,
            "ADR-0013 invariant #3 — average weighted score must stay within [0,1]");
    }

    [Fact]
    public async Task Invariant4_Determinism_Across_Independent_Runs()
    {
        // ADR-0013 invariant #4 — two independent passes over the same
        // corpus produce byte-identical (strategy, description) tuples.
        var corpus = BuildCorpus(CorpusSize);
        var resultsA = await RunCorpus(corpus);

        // Reset between runs so telemetry of run B is independent.
        MultiverseTelemetry.ResetForTests();
        var resultsB = await RunCorpus(corpus);

        for (var i = 0; i < CorpusSize; i++)
        {
            resultsA[i].AppliedStrategy.Should().Be(resultsB[i].AppliedStrategy,
                $"ADR-0013 invariant #4 — strategy must match across runs for plan {i}");
            resultsA[i].AppliedValidatorLabel.Should().Be(resultsB[i].AppliedValidatorLabel);
            resultsA[i].Description.Should().Be(resultsB[i].Description);
        }
    }

    private static async Task<List<SelfCorrectionOutcome>> RunCorpus(IReadOnlyList<SelfCorrectionRequest> corpus)
    {
        var writer = new StubWriter();
        using var sp = (ServiceProvider)BuildProvider(writer);
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();
        var outs = new List<SelfCorrectionOutcome>(corpus.Count);
        foreach (var req in corpus) outs.Add(await loop.CorrectAsync(req));
        return outs;
    }
}
