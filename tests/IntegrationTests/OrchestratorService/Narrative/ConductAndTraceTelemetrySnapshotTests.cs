using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Controllers;
using OrchestratorService.Services.Narrative;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the in-process snapshot store on
/// <see cref="ConductAndTraceTelemetry"/> and the
/// <c>/api/orchestrator/conduct-and-trace/diagnostics</c> endpoint
/// that surfaces it.
///
/// <para>
/// These tests run sequentially in the assembly because the snapshot
/// store is process-wide static state. Each test calls
/// <c>ResetForTests()</c> in its arrange phase.
/// </para>
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceTelemetrySnapshotTests
{
    private static readonly Guid PlanId = Guid.Parse("99999999-9999-9999-9999-999999999999");
    private static readonly Guid JobId  = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static ExperiencePlan SampleExperiencePlan() =>
        new(PlanId: "snap_plan",
            StyleProfileName: "Hollywood",
            ExecutionSlots: Array.Empty<ExecutionSlot>(),
            Shots: Array.Empty<Shot>(),
            ConversationSchedule: null,
            TotalDurationSeconds: 0);

    private static ConductAndTraceRequest BuildRequest() =>
        new(
            Conduct: new ConductionRequest(
                Plan:  TestNarrativePlanBuilder.Linear("snap_plan"),
                Beats: TestNarrativePlanBuilder.SimpleBeats(),
                StyleProfileName: "Hollywood"),
            NarrativePlanId: PlanId,
            JobId: JobId);

    private static IConfiguration ConfigWith(bool publishEnabled) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ConductAndTraceWorkflow.PublishEnabledKey] = publishEnabled ? "true" : "false"
        }).Build();

    private static ConductAndTraceWorkflow Build(
        IConfiguration cfg,
        Func<int>? writtenForCall = null,
        Exception? publisherException = null)
    {
        var conductor = new StubConductor(SampleExperiencePlan());
        var publisher = new StubPublisher(writtenForCall, publisherException);
        return new ConductAndTraceWorkflow(
            conductor, publisher,
            new DeterministicNarrativePlanIdMint(),
            cfg, NullLogger<ConductAndTraceWorkflow>.Instance);
    }

    [Fact]
    public void Empty_Snapshot_Is_All_Zero()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var s = ConductAndTraceTelemetry.Snapshot();
        s.Executions.Should().Be(0);
        s.Skipped.Should().Be(0);
        s.Published.Should().Be(0);
        s.Failed.Should().Be(0);
        s.TotalTracesWritten.Should().Be(0);
        s.AverageTracesPerPublished.Should().Be(0.0);
    }

    [Fact]
    public async Task Snapshot_Tallies_All_Three_Outcomes_And_Average()
    {
        ConductAndTraceTelemetry.ResetForTests();

        // 1× Skipped
        await Build(ConfigWith(false)).ExecuteAsync(BuildRequest());

        // 2× Published with 10 and 30 rows → avg 20
        await Build(ConfigWith(true), writtenForCall: () => 10).ExecuteAsync(BuildRequest());
        await Build(ConfigWith(true), writtenForCall: () => 30).ExecuteAsync(BuildRequest());

        // 1× Failed
        await Build(ConfigWith(true),
            publisherException: new InvalidOperationException("boom"))
            .ExecuteAsync(BuildRequest());

        var s = ConductAndTraceTelemetry.Snapshot();
        s.Executions.Should().Be(4);
        s.Skipped.Should().Be(1);
        s.Published.Should().Be(2);
        s.Failed.Should().Be(1);
        s.TotalTracesWritten.Should().Be(40);
        s.AverageTracesPerPublished.Should().Be(20.0);
    }

    [Fact]
    public void ResetForTests_Clears_All_Counts()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 5);
        ConductAndTraceTelemetry.Snapshot().Executions.Should().Be(1);

        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.Snapshot().Executions.Should().Be(0);
        ConductAndTraceTelemetry.Snapshot().Published.Should().Be(0);
        ConductAndTraceTelemetry.Snapshot().TotalTracesWritten.Should().Be(0);
    }

    [Fact]
    public void Snapshot_Is_A_Copy_Not_A_View()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 7);
        var first = ConductAndTraceTelemetry.Snapshot();

        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 3);
        var second = ConductAndTraceTelemetry.Snapshot();

        first.Executions.Should().Be(1);
        first.TotalTracesWritten.Should().Be(7);
        second.Executions.Should().Be(2);
        second.TotalTracesWritten.Should().Be(10);
    }

    [Fact]
    public void Diagnostics_Endpoint_Returns_Current_Snapshot()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Skipped, null);
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 12);
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);

        var workflow = new StubWorkflow();
        var ctrl = new ConductAndTraceController(
            workflow, NullLogger<ConductAndTraceController>.Instance);

        var action = ctrl.Diagnostics();

        var ok = action.Should().BeOfType<OkObjectResult>().Subject;
        var envelope = ok.Value.Should().BeOfType<SharedLibrary.Models.ApiResponse<ConductAndTraceTelemetrySnapshot>>().Subject;
        envelope.Success.Should().BeTrue();
        envelope.Data.Should().NotBeNull();
        envelope.Data!.Executions.Should().Be(3);
        envelope.Data.Skipped.Should().Be(1);
        envelope.Data.Published.Should().Be(1);
        envelope.Data.Failed.Should().Be(1);
        envelope.Data.TotalTracesWritten.Should().Be(12);
        envelope.Data.AverageTracesPerPublished.Should().Be(12.0);
        workflow.Calls.Should().Be(0, "diagnostics must not invoke the workflow");
    }

    private sealed class StubWorkflow : IConductAndTraceWorkflow
    {
        public int Calls { get; private set; }
        public Task<ConductAndTraceResult> ExecuteAsync(ConductAndTraceRequest r, CancellationToken ct = default)
        {
            Calls++;
            throw new InvalidOperationException("not expected to be called");
        }
    }
}
