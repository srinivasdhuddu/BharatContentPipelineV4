using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Services.Narrative;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the
/// <see cref="ConductAndTraceWorkflow"/> composition surface. Trace
/// publication is gated by the
/// <see cref="ConductAndTraceWorkflow.PublishEnabledKey"/> flag and is
/// best-effort: trace failures must not fail the workflow.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceWorkflowTests
{
    private static readonly Guid PlanId = Guid.Parse("99999999-9999-9999-9999-999999999999");
    private static readonly Guid JobId  = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static ExperiencePlan SampleExperiencePlan() =>
        new(
            PlanId: "wf_plan_1",
            StyleProfileName: "Hollywood",
            ExecutionSlots: Array.Empty<ExecutionSlot>(),
            Shots: Array.Empty<Shot>(),
            ConversationSchedule: null,
            TotalDurationSeconds: 0);

    private static ConductAndTraceRequest BuildRequest(string planHandle = "wf_plan_1") =>
        new(
            Conduct: new ConductionRequest(
                Plan:  TestNarrativePlanBuilder.Linear(planHandle),
                Beats: TestNarrativePlanBuilder.SimpleBeats(),
                StyleProfileName: "Hollywood"),
            NarrativePlanId: PlanId,
            JobId: JobId);

    private static IConfiguration ConfigWith(bool? publishEnabled)
    {
        var data = new Dictionary<string, string?>();
        if (publishEnabled.HasValue)
            data[ConductAndTraceWorkflow.PublishEnabledKey] = publishEnabled.Value ? "true" : "false";
        return new ConfigurationBuilder().AddInMemoryCollection(data).Build();
    }

    private static ConductAndTraceWorkflow Build(
        IConfiguration cfg,
        out StubConductor conductor,
        out StubPublisher publisher,
        Func<int>? writtenForCall = null,
        Exception? publisherException = null)
    {
        conductor = new StubConductor(SampleExperiencePlan());
        publisher = new StubPublisher(writtenForCall, publisherException);
        return new ConductAndTraceWorkflow(
            conductor, publisher,
            new DeterministicNarrativePlanIdMint(),
            cfg, NullLogger<ConductAndTraceWorkflow>.Instance);
    }

    [Fact]
    public async Task ExecuteAsync_Default_Skips_Publishing()
    {
        var wf = Build(ConfigWith(null), out var conductor, out var publisher);
        var result = await wf.ExecuteAsync(BuildRequest());

        result.PublishSkipped.Should().BeTrue();
        result.TracesWritten.Should().Be(0);
        result.ExperiencePlan.PlanId.Should().Be("wf_plan_1");
        conductor.Calls.Should().Be(1);
        publisher.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Flag_False_Skips_Publishing()
    {
        var wf = Build(ConfigWith(false), out _, out var publisher);
        var result = await wf.ExecuteAsync(BuildRequest());
        result.PublishSkipped.Should().BeTrue();
        publisher.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Flag_True_Publishes_And_Returns_Written()
    {
        var wf = Build(ConfigWith(true), out var conductor, out var publisher,
            writtenForCall: () => 17);

        var result = await wf.ExecuteAsync(BuildRequest());

        result.PublishSkipped.Should().BeFalse();
        result.TracesWritten.Should().Be(17);
        result.PublishOutcome.Should().Be(AudienceTracePublishOutcome.Published);
        conductor.Calls.Should().Be(1);
        publisher.Calls.Should().Be(1);
        publisher.LastPlanId.Should().Be(PlanId);
        publisher.LastJobId.Should().Be(JobId);
    }

    [Fact]
    public async Task ExecuteAsync_Trace_Failure_Does_Not_Fail_Workflow()
    {
        var wf = Build(ConfigWith(true), out _, out var publisher,
            publisherException: new InvalidOperationException("upstream blew up"));

        var result = await wf.ExecuteAsync(BuildRequest());

        result.ExperiencePlan.Should().NotBeNull();
        result.PublishSkipped.Should().BeFalse();
        result.TracesWritten.Should().Be(0);
        result.PublishOutcome.Should().Be(AudienceTracePublishOutcome.Failed);
        publisher.Calls.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_Conduct_Failure_Bubbles_And_Skips_Publish()
    {
        var conductor = new StubConductor(throwInstead: new InvalidOperationException("conduct boom"));
        var publisher = new StubPublisher();
        var wf = new ConductAndTraceWorkflow(
            conductor, publisher,
            new DeterministicNarrativePlanIdMint(),
            ConfigWith(true),
            NullLogger<ConductAndTraceWorkflow>.Instance);

        Func<Task> act = () => wf.ExecuteAsync(BuildRequest());

        await act.Should().ThrowAsync<InvalidOperationException>();
        conductor.Calls.Should().Be(1);
        publisher.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Throws_On_Empty_PlanId()
    {
        var wf = Build(ConfigWith(true), out _, out _);
        var bad = BuildRequest() with { NarrativePlanId = Guid.Empty };
        Func<Task> act = () => wf.ExecuteAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ExecuteAsync_Throws_On_Null_Request()
    {
        var wf = Build(ConfigWith(true), out _, out _);
        Func<Task> act = () => wf.ExecuteAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public void Default_Flag_Is_False()
    {
        ConductAndTraceWorkflow.PublishEnabledDefault.Should().BeFalse();
        ConductAndTraceWorkflow.PublishEnabledKey
            .Should().Be("OrchestratorService:AudienceTracePublishing:Enabled");
    }

    // ── Track 13: publish-outcome enum disambiguates the two zero-write states ──

    [Fact]
    public async Task ExecuteAsync_When_Skipped_Reports_Skipped_Outcome()
    {
        var wf = Build(ConfigWith(false), out _, out _);
        var result = await wf.ExecuteAsync(BuildRequest());
        result.PublishOutcome.Should().Be(AudienceTracePublishOutcome.Skipped);
        result.PublishSkipped.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Publisher_Returning_Zero_Is_Published_Not_Failed()
    {
        var wf = Build(ConfigWith(true), out _, out var publisher,
            writtenForCall: () => 0);
        var result = await wf.ExecuteAsync(BuildRequest());

        result.PublishOutcome.Should().Be(AudienceTracePublishOutcome.Published,
            "publisher returned successfully \u2014 0 rows is a valid published result, not a failure");
        result.TracesWritten.Should().Be(0);
        result.PublishSkipped.Should().BeFalse();
        publisher.Calls.Should().Be(1);
    }

    // ── Track 10: deterministic NarrativePlanId derivation ────────────────────

    [Fact]
    public async Task ExecuteAsync_Null_PlanId_Derives_Deterministically()
    {
        var wf = Build(ConfigWith(true), out _, out var publisher, writtenForCall: () => 3);
        var req = BuildRequest() with { NarrativePlanId = null };

        var result = await wf.ExecuteAsync(req);

        result.PublishSkipped.Should().BeFalse();
        result.TracesWritten.Should().Be(3);
        publisher.Calls.Should().Be(1);
        var expected = new DeterministicNarrativePlanIdMint().Mint(JobId, "wf_plan_1");
        publisher.LastPlanId.Should().Be(expected);
        publisher.LastJobId.Should().Be(JobId);
    }

    [Fact]
    public async Task ExecuteAsync_Null_PlanId_Same_Job_And_Plan_Yields_Same_Key()
    {
        var wf1 = Build(ConfigWith(true), out _, out var pub1, writtenForCall: () => 1);
        var wf2 = Build(ConfigWith(true), out _, out var pub2, writtenForCall: () => 1);

        await wf1.ExecuteAsync(BuildRequest() with { NarrativePlanId = null });
        await wf2.ExecuteAsync(BuildRequest() with { NarrativePlanId = null });

        pub1.LastPlanId.Should().Be(pub2.LastPlanId, "deterministic mint must collapse retries");
        pub1.LastPlanId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task ExecuteAsync_Null_PlanId_Different_Plan_Yields_Different_Key()
    {
        var wf = Build(ConfigWith(true), out _, out var publisher, writtenForCall: () => 1);

        await wf.ExecuteAsync(BuildRequest("wf_plan_A") with { NarrativePlanId = null });
        var firstKey = publisher.LastPlanId;
        await wf.ExecuteAsync(BuildRequest("wf_plan_B") with { NarrativePlanId = null });
        var secondKey = publisher.LastPlanId;

        firstKey.Should().NotBe(secondKey);
    }

    [Fact]
    public async Task ExecuteAsync_Caller_Provided_PlanId_Wins_Over_Mint()
    {
        var wf = Build(ConfigWith(true), out _, out var publisher, writtenForCall: () => 1);
        var explicitId = Guid.Parse("cafebabe-0000-0000-0000-000000000001");

        await wf.ExecuteAsync(BuildRequest() with { NarrativePlanId = explicitId });

        publisher.LastPlanId.Should().Be(explicitId);
        var mintedKey = new DeterministicNarrativePlanIdMint().Mint(JobId, "wf_plan_1");
        publisher.LastPlanId.Should().NotBe(mintedKey);
    }

    // ───────────────────────────────────────────────────────────────────────
    // Stubs (extracted to NarrativeTestStubs.cs for cross-fixture reuse)
    // ───────────────────────────────────────────────────────────────────────
}

