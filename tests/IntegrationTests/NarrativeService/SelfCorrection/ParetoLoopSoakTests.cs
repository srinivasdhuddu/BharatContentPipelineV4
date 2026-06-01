using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.NarrativeService.SelfCorrection;

/// <summary>
/// BNOS Commit 17 — soak / boot test for <see cref="SelfCorrectionRegistration"/>.
/// Exercises the exact DI block <c>Program.cs</c> uses, with the
/// <c>Multiverse:Enabled</c> flag flipped, end-to-end against a tension-collapsed
/// seed graph. No Kestrel — just the registration helper + a stub writer.
/// </summary>
public sealed class ParetoLoopSoakTests
{
    private sealed class StubWriter : INarrativeMutationWriter
    {
        public ConcurrentBag<NarrativeMutationAudit> Calls { get; } = new();
        public Guid AssignedId { get; } = Guid.Parse("ccccccc1-cccc-cccc-cccc-cccccccccccc");
        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
        {
            Calls.Add(audit);
            return Task.FromResult(AssignedId);
        }
    }

    private static IConfiguration ConfigWith(bool flag) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [SelfCorrectionRegistration.MultiverseEnabledKey] = flag.ToString()
            })
            .Build();

    private static IServiceProvider BuildProvider(bool flag, StubWriter writer)
    {
        var services = new ServiceCollection();
        services.AddSingleton<INarrativeMutationStrategy>(DefaultMutationStrategy.Instance);
        services.AddSingleton<INarrativeMutationWriter>(writer);
        services.AddBharatSelfCorrection(ConfigWith(flag));
        return services.BuildServiceProvider();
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
    public void Default_Wiring_Resolves_DefaultSelfCorrectionLoop()
    {
        // Phase I §G5 promotion — explicit false is the only way to opt out.
        using var sp = (ServiceProvider)BuildProvider(flag: false, new StubWriter());
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();
        loop.Should().BeOfType<DefaultSelfCorrectionLoop>();
        sp.GetService<IGraphVariantGenerator>().Should().BeNull("flag-off path must not pull Multiverse types");
        sp.GetService<IMultiObjectiveScorer>().Should().BeNull();
    }

    [Fact]
    public void Empty_Configuration_Defaults_To_ParetoBoundedSelfCorrectionLoop()
    {
        // BNOS Phase I §G5 promotion — Multiverse-Lite is now ON by default.
        // No "Multiverse:Enabled" key present anywhere in the config tree.
        var emptyConfig = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddSingleton<INarrativeMutationStrategy>(DefaultMutationStrategy.Instance);
        services.AddSingleton<INarrativeMutationWriter>(new StubWriter());
        services.AddBharatSelfCorrection(emptyConfig);
        using var sp = services.BuildServiceProvider();

        sp.GetRequiredService<ISelfCorrectionLoop>().Should().BeOfType<ParetoBoundedSelfCorrectionLoop>();
        sp.GetRequiredService<IGraphVariantGenerator>().Should().BeOfType<DefaultGraphVariantGenerator>();
        sp.GetRequiredService<IMultiObjectiveScorer>().Should().BeOfType<DefaultMultiObjectiveScorer>();
    }

    [Fact]
    public void Promotion_Default_Constant_Is_True()
    {
        SelfCorrectionRegistration.MultiverseEnabledDefault.Should().BeTrue(
            "Phase I §G5 promotion landed Multiverse-Lite as the production default.");
    }

    [Fact]
    public void Flag_On_Wiring_Resolves_ParetoBoundedSelfCorrectionLoop()
    {
        using var sp = (ServiceProvider)BuildProvider(flag: true, new StubWriter());
        sp.GetRequiredService<ISelfCorrectionLoop>().Should().BeOfType<ParetoBoundedSelfCorrectionLoop>();
        sp.GetRequiredService<IGraphVariantGenerator>().Should().BeOfType<DefaultGraphVariantGenerator>();
        sp.GetRequiredService<IMultiObjectiveScorer>().Should().BeOfType<DefaultMultiObjectiveScorer>();
    }

    [Fact]
    public async Task Flag_On_Soak_Mutates_TensionCollapsed_Graph_End_To_End()
    {
        var writer = new StubWriter();
        using var sp = (ServiceProvider)BuildProvider(flag: true, writer);
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();

        var outcome = await loop.CorrectAsync(new SelfCorrectionRequest(
            NarrativePlanId: Guid.NewGuid(),
            CurrentGraph: TensionCollapsedSeed(),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 1,
            CurrentTimeSeconds: 900));

        outcome.MutationApplied.Should().BeTrue();
        outcome.Description.Should().StartWith("pareto:");
        outcome.MutatedGraph.Should().NotBeNull();
        outcome.AuditEntryId.Should().Be(writer.AssignedId);
        writer.Calls.Should().HaveCount(1);
    }

    [Fact]
    public async Task Flag_On_Soak_Is_Deterministic_Across_Repeats()
    {
        var writerA = new StubWriter();
        var writerB = new StubWriter();
        using var spA = (ServiceProvider)BuildProvider(flag: true, writerA);
        using var spB = (ServiceProvider)BuildProvider(flag: true, writerB);

        var loopA = spA.GetRequiredService<ISelfCorrectionLoop>();
        var loopB = spB.GetRequiredService<ISelfCorrectionLoop>();

        var planId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var req = new SelfCorrectionRequest(
            NarrativePlanId: planId,
            CurrentGraph: TensionCollapsedSeed(),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 1,
            CurrentTimeSeconds: 900);

        var a = await loopA.CorrectAsync(req);
        var b = await loopB.CorrectAsync(req);

        a.AppliedStrategy.Should().Be(b.AppliedStrategy);
        a.AppliedValidatorLabel.Should().Be(b.AppliedValidatorLabel);
        a.Description.Should().Be(b.Description);
    }
}
