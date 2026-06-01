using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Controllers;
using OrchestratorService.Services.Narrative;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the combined
/// <c>/api/orchestrator/conduct-and-trace/diagnostics/full</c> endpoint
/// that exposes the cumulative snapshot AND the bounded rolling
/// window in a single call.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceFullDiagnosticsTests
{
    private sealed class StubWorkflow : IConductAndTraceWorkflow
    {
        public int Calls { get; private set; }
        public Task<ConductAndTraceResult> ExecuteAsync(ConductAndTraceRequest r, CancellationToken ct = default)
        {
            Calls++;
            throw new InvalidOperationException("not expected to be called");
        }
    }

    private static ConductAndTraceController BuildController(out StubWorkflow wf)
    {
        wf = new StubWorkflow();
        return new ConductAndTraceController(wf, NullLogger<ConductAndTraceController>.Instance);
    }

    [Fact]
    public void Empty_State_Returns_Zeroed_AllTime_And_Window()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var ctrl = BuildController(out var wf);

        var ok = ctrl.DiagnosticsFull().Should().BeOfType<OkObjectResult>().Subject;
        var envelope = ok.Value.Should()
            .BeOfType<SharedLibrary.Models.ApiResponse<ConductAndTraceFullDiagnostics>>().Subject;

        envelope.Success.Should().BeTrue();
        envelope.Data!.AllTime.Executions.Should().Be(0);
        envelope.Data.Window.Capacity.Should().Be(ConductAndTraceTelemetry.WindowCapacity);
        envelope.Data.Window.Size.Should().Be(0);
        envelope.Data.Window.FailureRatio.Should().Be(0.0);
        wf.Calls.Should().Be(0, "diagnostics must not invoke the workflow");
    }

    [Fact]
    public void Full_View_Distinguishes_Cumulative_From_Recent_Recovery()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        // Saturate failures, then scroll them off with clean publishes.
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 3);

        var ctrl = BuildController(out _);
        var ok = ctrl.DiagnosticsFull().Should().BeOfType<OkObjectResult>().Subject;
        var envelope = ok.Value.Should()
            .BeOfType<SharedLibrary.Models.ApiResponse<ConductAndTraceFullDiagnostics>>().Subject;

        envelope.Data!.AllTime.Failed.Should().Be(cap,
            "all-time tally must remember the historic burst");
        envelope.Data.AllTime.Published.Should().Be(cap);
        envelope.Data.AllTime.TotalTracesWritten.Should().Be(cap * 3L);

        envelope.Data.Window.Size.Should().Be(cap);
        envelope.Data.Window.Failed.Should().Be(0,
            "windowed view must reflect that the burst has scrolled off");
        envelope.Data.Window.FailureRatio.Should().Be(0.0);
    }

    [Fact]
    public void Skipped_Bumps_AllTime_But_Not_Window()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 5; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Skipped, null);

        var ctrl = BuildController(out _);
        var ok = ctrl.DiagnosticsFull().Should().BeOfType<OkObjectResult>().Subject;
        var envelope = ok.Value.Should()
            .BeOfType<SharedLibrary.Models.ApiResponse<ConductAndTraceFullDiagnostics>>().Subject;

        envelope.Data!.AllTime.Skipped.Should().Be(5);
        envelope.Data.AllTime.Executions.Should().Be(5);
        envelope.Data.Window.Size.Should().Be(0,
            "Skipped must not enter the publish-attempts window");
    }

    [Fact]
    public void Slim_Diagnostics_Endpoint_Still_Returns_AllTime_Only()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 7);

        var ctrl = BuildController(out _);
        var ok = ctrl.Diagnostics().Should().BeOfType<OkObjectResult>().Subject;
        var envelope = ok.Value.Should()
            .BeOfType<SharedLibrary.Models.ApiResponse<ConductAndTraceTelemetrySnapshot>>().Subject;

        envelope.Data!.Published.Should().Be(1);
        envelope.Data.TotalTracesWritten.Should().Be(7);
    }
}
