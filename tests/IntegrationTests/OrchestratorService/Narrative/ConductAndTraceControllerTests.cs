using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting;
using Microsoft.AspNetCore.Mvc;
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
/// BNOS Phase I §H-4 follow-up — pin the
/// <see cref="ConductAndTraceController"/> HTTP surface. The controller
/// is a thin shim: validates inputs, calls
/// <see cref="IConductAndTraceWorkflow.ExecuteAsync"/>, projects the
/// result into a slim DTO. Heavy lifting (gating, mint, best-effort
/// publish) is asserted by the workflow's own tests.
/// </summary>
public sealed class ConductAndTraceControllerTests
{
    private static readonly Guid JobId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static ExperiencePlan SamplePlan() =>
        new(
            PlanId: "ctrl_plan_1",
            StyleProfileName: "Hollywood",
            ExecutionSlots: Array.Empty<ExecutionSlot>(),
            Shots: Array.Empty<Shot>(),
            ConversationSchedule: null,
            TotalDurationSeconds: 0);

    private static ConductAndTraceHttpRequest BuildBody(
        Guid? planId = null,
        string planHandle = "ctrl_plan_1") =>
        new(
            Conduct: new ConductionRequest(
                Plan:  TestNarrativePlanBuilder.Linear(planHandle),
                Beats: TestNarrativePlanBuilder.SimpleBeats(),
                StyleProfileName: "Hollywood"),
            NarrativePlanId: planId,
            JobId: JobId);

    private static ConductAndTraceController BuildController(StubWorkflow workflow) =>
        new(workflow, NullLogger<ConductAndTraceController>.Instance);

    [Fact]
    public async Task Execute_Forwards_Request_And_Returns_Slim_Response()
    {
        var workflow = new StubWorkflow(new ConductAndTraceResult(SamplePlan(), TracesWritten: 7, PublishSkipped: false, PublishOutcome: AudienceTracePublishOutcome.Published));
        var controller = BuildController(workflow);

        var explicitId = Guid.Parse("cafebabe-0000-0000-0000-000000000001");
        var actionResult = await controller.Execute(BuildBody(planId: explicitId), CancellationToken.None);

        var ok = actionResult.Should().BeOfType<OkObjectResult>().Subject;
        var envelope = ok.Value.Should().BeAssignableTo<SharedLibrary.Models.ApiResponse<ConductAndTraceResponse>>().Subject;
        envelope.Success.Should().BeTrue();
        envelope.Data!.ExperiencePlanId.Should().Be("ctrl_plan_1");
        envelope.Data.TracesWritten.Should().Be(7);
        envelope.Data.PublishSkipped.Should().BeFalse();
        envelope.Data.PublishOutcome.Should().Be("Published");

        workflow.LastRequest.Should().NotBeNull();
        workflow.LastRequest!.NarrativePlanId.Should().Be(explicitId);
        workflow.LastRequest.JobId.Should().Be(JobId);
    }

    [Fact]
    public async Task Execute_Forwards_Null_PlanId_For_Deterministic_Mint()
    {
        var workflow = new StubWorkflow(new ConductAndTraceResult(SamplePlan(), TracesWritten: 0, PublishSkipped: true, PublishOutcome: AudienceTracePublishOutcome.Skipped));
        var controller = BuildController(workflow);

        await controller.Execute(BuildBody(planId: null), CancellationToken.None);

        workflow.LastRequest!.NarrativePlanId.Should().BeNull();
    }

    [Fact]
    public async Task Execute_Returns_400_When_Body_Null()
    {
        var workflow = new StubWorkflow(new ConductAndTraceResult(SamplePlan(), 0, true, AudienceTracePublishOutcome.Skipped));
        var controller = BuildController(workflow);

        var actionResult = await controller.Execute(null, CancellationToken.None);

        actionResult.Should().BeOfType<BadRequestObjectResult>();
        workflow.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Execute_Returns_400_When_PlanId_Is_Empty_Guid()
    {
        var workflow = new StubWorkflow(new ConductAndTraceResult(SamplePlan(), 0, true, AudienceTracePublishOutcome.Skipped));
        var controller = BuildController(workflow);

        var actionResult = await controller.Execute(BuildBody(planId: Guid.Empty), CancellationToken.None);

        actionResult.Should().BeOfType<BadRequestObjectResult>();
        workflow.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Execute_Translates_Workflow_ArgumentException_To_400()
    {
        var workflow = new StubWorkflow(throwInstead: new ArgumentException("bad input"));
        var controller = BuildController(workflow);

        var actionResult = await controller.Execute(BuildBody(planId: null), CancellationToken.None);

        var bad = actionResult.Should().BeOfType<BadRequestObjectResult>().Subject;
        bad.Value.Should().BeAssignableTo<SharedLibrary.Models.ApiResponse<ConductAndTraceResponse>>()
           .Which.Success.Should().BeFalse();
    }

    [Fact]
    public async Task Execute_Lets_Other_Exceptions_Bubble()
    {
        var workflow = new StubWorkflow(throwInstead: new InvalidOperationException("upstream boom"));
        var controller = BuildController(workflow);

        Func<Task> act = () => controller.Execute(BuildBody(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    private sealed class StubWorkflow : IConductAndTraceWorkflow
    {
        private readonly ConductAndTraceResult? _result;
        private readonly Exception? _throw;
        public int Calls { get; private set; }
        public ConductAndTraceRequest? LastRequest { get; private set; }

        public StubWorkflow(ConductAndTraceResult result) { _result = result; }
        public StubWorkflow(Exception throwInstead) { _throw = throwInstead; }

        public Task<ConductAndTraceResult> ExecuteAsync(ConductAndTraceRequest request, CancellationToken ct = default)
        {
            Calls++;
            LastRequest = request;
            if (_throw is not null) throw _throw;
            return Task.FromResult(_result!);
        }
    }
}
