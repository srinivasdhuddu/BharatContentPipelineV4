using System;
using System.Collections.Generic;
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
/// BNOS Phase I §H-4 follow-up — pins the per-failure-reason
/// breakdown surfaced via
/// <see cref="ConductAndTraceTelemetry.RecordFailure"/> and the
/// <c>FailuresByReason</c> dictionary on the snapshot.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceTelemetryReasonTests
{
    private static readonly Guid PlanId = Guid.Parse("99999999-9999-9999-9999-999999999999");
    private static readonly Guid JobId  = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static ExperiencePlan SampleExperiencePlan() =>
        new(PlanId: "reason_plan",
            StyleProfileName: "Hollywood",
            ExecutionSlots: Array.Empty<ExecutionSlot>(),
            Shots: Array.Empty<Shot>(),
            ConversationSchedule: null,
            TotalDurationSeconds: 0);

    private static ConductAndTraceRequest BuildRequest() =>
        new(
            Conduct: new ConductionRequest(
                Plan:  TestNarrativePlanBuilder.Linear("reason_plan"),
                Beats: TestNarrativePlanBuilder.SimpleBeats(),
                StyleProfileName: "Hollywood"),
            NarrativePlanId: PlanId,
            JobId: JobId);

    private static IConfiguration ConfigWith(bool publishEnabled) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ConductAndTraceWorkflow.PublishEnabledKey] = publishEnabled ? "true" : "false"
        }).Build();

    private static ConductAndTraceWorkflow Build(IConfiguration cfg, Exception publisherException)
    {
        var conductor = new StubConductor(SampleExperiencePlan());
        var publisher = new StubPublisher(throwInstead: publisherException);
        return new ConductAndTraceWorkflow(
            conductor, publisher,
            new DeterministicNarrativePlanIdMint(),
            cfg, NullLogger<ConductAndTraceWorkflow>.Instance);
    }

    [Fact]
    public void Empty_Snapshot_Has_Empty_Reasons_Dictionary()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var s = ConductAndTraceTelemetry.Snapshot();
        s.FailuresByReason.Should().NotBeNull();
        s.FailuresByReason.Should().BeEmpty();
    }

    [Fact]
    public void RecordFailure_Bumps_Per_Reason_And_Failed_Counter()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("TimeoutException");

        var s = ConductAndTraceTelemetry.Snapshot();
        s.Failed.Should().Be(3);
        s.FailuresByReason.Should().HaveCount(2);
        s.FailuresByReason["HttpRequestException"].Should().Be(2);
        s.FailuresByReason["TimeoutException"].Should().Be(1);
    }

    [Fact]
    public void Null_Or_Whitespace_Reason_Folds_To_Unknown()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure(null!);
        ConductAndTraceTelemetry.RecordFailure("");
        ConductAndTraceTelemetry.RecordFailure("   ");

        var s = ConductAndTraceTelemetry.Snapshot();
        s.Failed.Should().Be(3);
        s.FailuresByReason.Should().HaveCount(1);
        s.FailuresByReason["Unknown"].Should().Be(3);
    }

    [Fact]
    public async Task Workflow_Failure_Records_Exception_Type_Name()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var wf = Build(ConfigWith(true),
            publisherException: new InvalidOperationException("boom"));

        var result = await wf.ExecuteAsync(BuildRequest());
        result.PublishOutcome.Should().Be(AudienceTracePublishOutcome.Failed);

        var s = ConductAndTraceTelemetry.Snapshot();
        s.Failed.Should().Be(1);
        s.FailuresByReason.Should().ContainKey("InvalidOperationException")
            .WhoseValue.Should().Be(1);
    }

    [Fact]
    public async Task Workflow_Failure_With_Different_Exceptions_Buckets_Independently()
    {
        ConductAndTraceTelemetry.ResetForTests();

        await Build(ConfigWith(true), new InvalidOperationException("a"))
            .ExecuteAsync(BuildRequest());
        await Build(ConfigWith(true), new InvalidOperationException("b"))
            .ExecuteAsync(BuildRequest());
        await Build(ConfigWith(true), new ArgumentNullException("c"))
            .ExecuteAsync(BuildRequest());

        var s = ConductAndTraceTelemetry.Snapshot();
        s.Failed.Should().Be(3);
        s.FailuresByReason["InvalidOperationException"].Should().Be(2);
        s.FailuresByReason["ArgumentNullException"].Should().Be(1);
    }

    [Fact]
    public void Snapshot_Returns_A_Reasons_Copy_Not_A_View()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("X");
        var first = ConductAndTraceTelemetry.Snapshot().FailuresByReason;

        ConductAndTraceTelemetry.RecordFailure("X");
        ConductAndTraceTelemetry.RecordFailure("Y");

        first.Should().HaveCount(1);
        first["X"].Should().Be(1, "snapshot must be a point-in-time copy");

        var second = ConductAndTraceTelemetry.Snapshot().FailuresByReason;
        second.Should().HaveCount(2);
        second["X"].Should().Be(2);
        second["Y"].Should().Be(1);
    }

    [Fact]
    public void ResetForTests_Clears_Reason_Buckets()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("Whatever");
        ConductAndTraceTelemetry.Snapshot().FailuresByReason.Should().HaveCount(1);

        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.Snapshot().FailuresByReason.Should().BeEmpty();
    }
}
