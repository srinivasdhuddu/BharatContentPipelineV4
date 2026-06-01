using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting;
using IntegrationTests.Narrative.Multiverse;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NarrativeService.Services.SelfCorrection;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Smoke;

/// <summary>
/// BNOS Phase I §H-5 — end-to-end in-process plan-to-render smoke.
///
/// <para>
/// Exercises the ADR-0012 chokepoint <see cref="DefaultCinematicConductor.Instance"/>
/// against a canonical two-scene linear plan, asserting the conductor produces
/// the render-ready outputs (slots, shots, total-duration) every downstream
/// renderer / lab pipeline depends on. Pure in-process — no Docker, no DB,
/// no Kestrel — so it can run in CI nightly and in the
/// <c>scripts/smoke.ps1</c> "fresh checkout" loop.
/// </para>
/// <para>
/// Gated behind the <c>Smoke</c> trait so the standard
/// <c>dotnet test</c> run does NOT pick it up implicitly. Invoke explicitly via:
/// <c>dotnet test --filter Category=Smoke</c>.
/// </para>
/// </summary>
public sealed class PlanToRenderSmokeTests
{
    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Plan_To_Render_Pipeline_Produces_RenderReady_ExperiencePlan()
    {
        var conductor = DefaultCinematicConductor.Instance;
        var request = new ConductionRequest(
            Plan:             TestNarrativePlanBuilder.Linear("smoke_plan_001"),
            Beats:            TestNarrativePlanBuilder.SimpleBeats(),
            StyleProfileName: "Hollywood");

        var experience = await conductor.ConductAsync(request);

        experience.Should().NotBeNull();
        experience.PlanId.Should().Be("smoke_plan_001");
        experience.StyleProfileName.Should().Be("Hollywood");

        // Every ENG node must reach a render slot — empty schedule = render starves.
        var scheduledNodeIds = experience.ExecutionSlots.SelectMany(s => s.NodeIds).ToList();
        scheduledNodeIds.Should().Contain(new[] { "n_0", "n_1" },
            "the renderer needs every ENG node to reach a slot");

        // Every beat must compile to exactly one shot — missing shots = silent renders.
        experience.Shots.Should().HaveCount(2,
            "the performance compiler emits one shot per beat");
        experience.Shots[0].BeatId.Should().Be("b_0");
        experience.Shots[1].BeatId.Should().Be("b_1");

        // Total duration must be positive — zero-second plans render to nothing.
        experience.TotalDurationSeconds.Should().BeGreaterThan(0);
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Plan_To_Render_Pipeline_Is_Deterministic_Across_Repeats()
    {
        // Pipeline must be byte-identical across runs — flake here = render diff
        // hashes drift = downstream cache busts that are not real changes.
        var conductor = DefaultCinematicConductor.Instance;
        var request = new ConductionRequest(
            Plan:             TestNarrativePlanBuilder.Linear("smoke_plan_002"),
            Beats:            TestNarrativePlanBuilder.SimpleBeats(),
            StyleProfileName: "Hollywood");

        var a = await conductor.ConductAsync(request);
        var b = await conductor.ConductAsync(request);

        a.Should().BeEquivalentTo(b);
    }
}

/// <summary>
/// BNOS Phase I §H-5 — Plan → Render → Audit smoke (audit-row pin).
///
/// <para>
/// Companion to <see cref="PlanToRenderSmokeTests"/>. Where the parent class
/// pins the conductor's render-ready outputs, this fixture closes the
/// audit half of the §H-5 mandate: for a known-seed plan, the
/// self-correction surface MUST produce exactly the pinned number of
/// <c>intel.NarrativeMutationAudit</c> rows, and those rows MUST carry the
/// deterministic <c>(NarrativePlanId, AppliedStrategy)</c> tuple that
/// downstream replay surfaces (FrontierReplayController) depend on.
/// </para>
/// <para>
/// Telemetry-touching, so serialised against
/// <see cref="MultiverseTelemetryTestCollection"/>. Pure in-process — no
/// Kestrel, no DB, no clock, no random.
/// </para>
/// </summary>
[Collection(nameof(MultiverseTelemetryTestCollection))]
public sealed class PlanToRenderAuditSmokeTests
{
    public PlanToRenderAuditSmokeTests() => MultiverseTelemetry.ResetForTests();

    private sealed class StubWriter : INarrativeMutationWriter
    {
        public ConcurrentQueue<NarrativeMutationAudit> Calls { get; } = new();
        public Guid AssignedId { get; } = Guid.Parse("aaaaaaa1-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public Task<Guid> AppendAsync(NarrativeMutationAudit audit, CancellationToken ct = default)
        {
            Calls.Enqueue(audit);
            return Task.FromResult(AssignedId);
        }
    }

    private static IServiceProvider BuildProvider(StubWriter writer)
    {
        var services = new ServiceCollection();
        services.AddSingleton<INarrativeMutationStrategy>(DefaultMutationStrategy.Instance);
        services.AddSingleton<INarrativeMutationWriter>(writer);
        services.AddBharatSelfCorrection(new ConfigurationBuilder().Build());
        return services.BuildServiceProvider();
    }

    private static SelfCorrectionRequest BuildKnownSeed(Guid planId)
    {
        // Tension-collapsed seed graph with stable IDs — matches the canonical
        // shape used by ParetoLoopSoakTests so the same audit-row strategy
        // pins are exercised here.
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
        return new SelfCorrectionRequest(
            NarrativePlanId: planId,
            CurrentGraph: new NarrativeGraph(nodes, edges),
            FailedScorerNames: new[] { "clip" },
            IterationNumber: 1,
            CurrentTimeSeconds: 900);
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Plan_To_Render_To_Audit_Pins_Single_Row_For_Known_Seed()
    {
        // §H-5 audit pin — one plan through the full self-correction surface
        // produces EXACTLY one audit row, attributed to the known plan ID.
        var planId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var writer = new StubWriter();
        using var sp = (ServiceProvider)BuildProvider(writer);
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();

        var outcome = await loop.CorrectAsync(BuildKnownSeed(planId));

        outcome.MutationApplied.Should().BeTrue("§H-5 — known seed must trigger correction");
        outcome.AuditEntryId.Should().Be(writer.AssignedId,
            "§H-5 — outcome must reference the single-writer's assigned ID (ADR-0010)");

        writer.Calls.Should().HaveCount(1, "§H-5 — exactly one audit row per plan");
        var audit = writer.Calls.Single();
        audit.NarrativePlanId.Should().Be(planId,
            "§H-5 — audit row must be attributed to the seed plan");
        audit.IterationNumber.Should().Be(1);
        audit.TriggeringValidatorLabel.Should().NotBeNullOrEmpty();
        audit.Strategy.Should().NotBeNullOrEmpty(
            "§H-5 — Strategy is the FrontierReplayController join key (must be deterministic + non-empty)");
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Plan_To_Render_To_Audit_Is_Byte_Identical_Across_Repeats()
    {
        // §H-5 audit pin — running the same plan twice (independent providers)
        // produces byte-identical audit rows. Determinism here is the contract
        // FrontierReplayController and the Cinematic IDE replay surface rely on.
        var planId = Guid.Parse("99999999-8888-7777-6666-555555555555");
        var writerA = new StubWriter();
        var writerB = new StubWriter();
        using var spA = (ServiceProvider)BuildProvider(writerA);
        using var spB = (ServiceProvider)BuildProvider(writerB);

        var outcomeA = await spA.GetRequiredService<ISelfCorrectionLoop>().CorrectAsync(BuildKnownSeed(planId));
        var outcomeB = await spB.GetRequiredService<ISelfCorrectionLoop>().CorrectAsync(BuildKnownSeed(planId));

        outcomeA.AppliedStrategy.Should().Be(outcomeB.AppliedStrategy);
        outcomeA.AppliedValidatorLabel.Should().Be(outcomeB.AppliedValidatorLabel);
        outcomeA.Description.Should().Be(outcomeB.Description);

        writerA.Calls.Should().HaveCount(1);
        writerB.Calls.Should().HaveCount(1);
        var auditA = writerA.Calls.Single();
        var auditB = writerB.Calls.Single();
        auditA.NarrativePlanId.Should().Be(auditB.NarrativePlanId);
        auditA.TriggeringValidatorLabel.Should().Be(auditB.TriggeringValidatorLabel);
        auditA.Strategy.Should().Be(auditB.Strategy);
        auditA.IterationNumber.Should().Be(auditB.IterationNumber);
        auditA.DiagnosticMessage.Should().Be(auditB.DiagnosticMessage,
            "§H-5 — FrontierAuditPayload must be byte-identical across runs (replay determinism)");
    }

    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Plan_To_Render_To_Audit_Pins_Conductor_And_Audit_Plan_Ids_Match()
    {
        // §H-5 — when the same plan flows through the conductor (render half)
        // and the self-correction loop (audit half), the IDs match.
        // ExperiencePlan.PlanId is a string; NarrativeMutationAudit.NarrativePlanId
        // is a Guid — the bridge is the caller's plan-id derivation.
        const string planIdString = "smoke_plan_h5_001";
        var planIdGuid = NarrativePlanIdHelper.DeterministicGuidFor(planIdString);

        // Render half — conductor produces ExperiencePlan.
        var conductor = DefaultCinematicConductor.Instance;
        var experience = await conductor.ConductAsync(new ConductionRequest(
            Plan:             TestNarrativePlanBuilder.Linear(planIdString),
            Beats:            TestNarrativePlanBuilder.SimpleBeats(),
            StyleProfileName: "Hollywood"));
        experience.PlanId.Should().Be(planIdString);

        // Audit half — self-correction emits an audit row attributed to the
        // same logical plan (caller-derived Guid).
        var writer = new StubWriter();
        using var sp = (ServiceProvider)BuildProvider(writer);
        var loop = sp.GetRequiredService<ISelfCorrectionLoop>();
        await loop.CorrectAsync(BuildKnownSeed(planIdGuid));

        writer.Calls.Should().HaveCount(1);
        writer.Calls.Single().NarrativePlanId.Should().Be(planIdGuid,
            "§H-5 — render half and audit half must agree on the plan identity");
    }
}

/// <summary>
/// Test-only helper — derives a deterministic Guid from a plan-id string.
/// Mirrors what production callers will do once the conductor and the
/// self-correction surface share a single plan-id resolution path.
/// </summary>
internal static class NarrativePlanIdHelper
{
    public static Guid DeterministicGuidFor(string planId)
    {
        // SHA1 → 16-byte truncation → Guid. Stable across runs / processes.
        using var sha = System.Security.Cryptography.SHA1.Create();
        var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(planId));
        var guidBytes = new byte[16];
        Array.Copy(bytes, guidBytes, 16);
        return new Guid(guidBytes);
    }
}
