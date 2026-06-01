using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Controllers;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins:
///   1. The <c>Share</c> field on <see cref="ConductAndTraceReasonCount"/>
///      (fraction of in-scope failures attributable to the reason).
///   2. The new <c>GET /api/orchestrator/conduct-and-trace/diagnostics/reasons</c>
///      endpoint that returns Top-N reasons for both scopes plus their
///      failure denominators.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceReasonsDiagnosticsTests
{
    private sealed class StubWorkflow : IConductAndTraceWorkflow
    {
        public Task<ConductAndTraceResult> ExecuteAsync(ConductAndTraceRequest r, CancellationToken ct = default)
            => throw new InvalidOperationException("not expected to be called");
    }

    private static ConductAndTraceController BuildController()
        => new(new StubWorkflow(), NullLogger<ConductAndTraceController>.Instance);

    private static ConductAndTraceReasonsDiagnostics CallReasons(ConductAndTraceController c)
    {
        var ok = c.DiagnosticsReasons().Should().BeOfType<OkObjectResult>().Subject;
        var envelope = ok.Value.Should()
            .BeOfType<SharedLibrary.Models.ApiResponse<ConductAndTraceReasonsDiagnostics>>().Subject;
        envelope.Success.Should().BeTrue();
        return envelope.Data!;
    }

    [Fact]
    public void Share_Sums_To_One_Across_Full_Reason_Map()
    {
        var input = new Dictionary<string, long> { ["A"] = 3, ["B"] = 1 };
        var top = ConductAndTraceTelemetry.ComputeTopReasons(input, limit: 10);
        top[0].Reason.Should().Be("A"); top[0].Share.Should().BeApproximately(0.75, 1e-9);
        top[1].Reason.Should().Be("B"); top[1].Share.Should().BeApproximately(0.25, 1e-9);
    }

    [Fact]
    public void Share_Is_Computed_Against_Full_Map_Even_When_Top_Is_Trimmed()
    {
        var input = new Dictionary<string, long>
        {
            ["AAA"] = 1, ["BBB"] = 1, ["CCC"] = 1, ["DDD"] = 1,
        };
        var top = ConductAndTraceTelemetry.ComputeTopReasons(input, limit: 2);
        top.Should().HaveCount(2);
        top[0].Share.Should().BeApproximately(0.25, 1e-9);
        top[1].Share.Should().BeApproximately(0.25, 1e-9);
    }

    [Fact]
    public void Share_Is_Stable_When_Counts_Sum_To_Zero_Edge_Case()
    {
        var input = new Dictionary<string, long> { ["X"] = 0 };
        var top = ConductAndTraceTelemetry.ComputeTopReasons(input);
        top.Should().HaveCount(1);
        top[0].Count.Should().Be(0);
        top[0].Share.Should().Be(0.0);
    }

    [Fact]
    public void DiagnosticsReasons_Empty_State_Returns_Empty_Top_Lists()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var d = CallReasons(BuildController());

        d.AllTime.TotalFailures.Should().Be(0);
        d.AllTime.DistinctReasons.Should().Be(0);
        d.AllTime.TopReasons.Should().BeEmpty();
        d.Window.TotalFailures.Should().Be(0);
        d.Window.DistinctReasons.Should().Be(0);
        d.Window.TopReasons.Should().BeEmpty();
    }

    [Fact]
    public void DiagnosticsReasons_Returns_AllTime_Top_With_Shares()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 3; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("TimeoutException");

        var d = CallReasons(BuildController());

        d.AllTime.TotalFailures.Should().Be(4);
        d.AllTime.DistinctReasons.Should().Be(2);
        d.AllTime.TopReasons.Should().HaveCount(2);
        d.AllTime.TopReasons[0].Reason.Should().Be("HttpRequestException");
        d.AllTime.TopReasons[0].Count.Should().Be(3);
        d.AllTime.TopReasons[0].Share.Should().BeApproximately(0.75, 1e-9);
        d.AllTime.TopReasons[1].Reason.Should().Be("TimeoutException");
        d.AllTime.TopReasons[1].Share.Should().BeApproximately(0.25, 1e-9);
    }

    [Fact]
    public void DiagnosticsReasons_AllTime_Vs_Window_Diverge_After_Eviction()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        ConductAndTraceTelemetry.RecordFailure("A");
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var d = CallReasons(BuildController());

        d.AllTime.TotalFailures.Should().Be(1,
            "all-time map remembers the historic A failure");
        d.AllTime.DistinctReasons.Should().Be(1);
        d.AllTime.TopReasons.Should().HaveCount(1);
        d.AllTime.TopReasons[0].Reason.Should().Be("A");
        d.AllTime.TopReasons[0].Share.Should().Be(1.0);

        d.Window.TotalFailures.Should().Be(0,
            "window has scrolled the A failure off");
        d.Window.DistinctReasons.Should().Be(0);
        d.Window.TopReasons.Should().BeEmpty();
    }
}
