using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the Top-N failure-reason
/// surface added to <see cref="ConductAndTraceTelemetrySnapshot"/>,
/// <see cref="ConductAndTraceWindowedSnapshot"/> and the
/// <see cref="ConductAndTraceHealthCheck"/> probe payload.
/// Ordering is deterministic: count descending, ties broken by
/// ordinal-ascending reason key. Capped at
/// <see cref="ConductAndTraceTelemetry.TopReasonsLimit"/>.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceTopReasonsTests
{
    [Fact]
    public void Empty_Map_Yields_Empty_Top_List()
    {
        var top = ConductAndTraceTelemetry.ComputeTopReasons(
            new Dictionary<string, long>());
        top.Should().BeEmpty();
    }

    [Fact]
    public void Top_Reasons_Sort_By_Count_Desc_Then_Ordinal_Asc()
    {
        var input = new Dictionary<string, long>
        {
            ["BBB"] = 1,
            ["AAA"] = 1,
            ["CCC"] = 5,
            ["DDD"] = 2,
        };
        var top = ConductAndTraceTelemetry.ComputeTopReasons(input);
        top.Should().HaveCount(4);
        top[0].Reason.Should().Be("CCC");  top[0].Count.Should().Be(5);
        top[1].Reason.Should().Be("DDD");  top[1].Count.Should().Be(2);
        top[2].Reason.Should().Be("AAA");  top[2].Count.Should().Be(1);
        top[3].Reason.Should().Be("BBB");  top[3].Count.Should().Be(1);
    }

    [Fact]
    public void Top_Reasons_Honour_Limit_Cap()
    {
        var input = new Dictionary<string, long>();
        for (var i = 0; i < 20; i++) input[$"R{i:D2}"] = i + 1;

        var top = ConductAndTraceTelemetry.ComputeTopReasons(input);
        top.Should().HaveCount(ConductAndTraceTelemetry.TopReasonsLimit);
        top[0].Reason.Should().Be("R19");  top[0].Count.Should().Be(20);
    }

    [Fact]
    public void Snapshot_Top_Reasons_Reflect_All_Time_Map()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("A");
        ConductAndTraceTelemetry.RecordFailure("A");
        ConductAndTraceTelemetry.RecordFailure("B");

        var s = ConductAndTraceTelemetry.Snapshot();
        s.TopFailureReasons.Should().HaveCount(2);
        s.TopFailureReasons[0].Reason.Should().Be("A");
        s.TopFailureReasons[0].Count.Should().Be(2);
        s.TopFailureReasons[1].Reason.Should().Be("B");
    }

    [Fact]
    public void Windowed_Snapshot_Top_Reasons_Reflect_Window_Map()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("Beta");
        ConductAndTraceTelemetry.RecordFailure("Alpha");
        ConductAndTraceTelemetry.RecordFailure("Alpha");

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.TopFailureReasons[0].Reason.Should().Be("Alpha");
        w.TopFailureReasons[0].Count.Should().Be(2);
        w.TopFailureReasons[1].Reason.Should().Be("Beta");
    }

    [Fact]
    public void Empty_State_Has_Empty_Top_Reasons_On_Both_Snapshots()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.Snapshot().TopFailureReasons.Should().BeEmpty();
        ConductAndTraceTelemetry.WindowedSnapshot().TopFailureReasons.Should().BeEmpty();
    }

    [Fact]
    public async Task Health_Probe_Surfaces_Top_Reasons_Array()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 8; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("TimeoutException");

        var cfg = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [ConductAndTraceHealthCheck.WarmupAttemptsKey]      = "1",
                [ConductAndTraceHealthCheck.UseRollingWindowKey]    = "true",
                [ConductAndTraceHealthCheck.DegradedThresholdKey]   = "0.10",
                [ConductAndTraceHealthCheck.UnhealthyThresholdKey]  = "0.99",
            }).Build();

        var check = new ConductAndTraceHealthCheck(cfg);
        var ctx = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration("conduct_and_trace", check, default, default)
        };
        var r = await check.CheckHealthAsync(ctx);

        r.Status.Should().Be(HealthStatus.Degraded);
        r.Data["dominantReason"].Should().Be("HttpRequestException");
        var top = r.Data["topReasons"]
            .Should().BeAssignableTo<IReadOnlyList<ConductAndTraceReasonCount>>().Subject;
        top.Should().HaveCount(2);
        top[0].Reason.Should().Be("HttpRequestException");
        top[0].Count.Should().Be(2);
        top[1].Reason.Should().Be("TimeoutException");
    }

    [Fact]
    public async Task Health_Probe_Top_Reasons_Absent_When_No_Failures()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 5; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var cfg = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [ConductAndTraceHealthCheck.WarmupAttemptsKey] = "1",
            }).Build();

        var check = new ConductAndTraceHealthCheck(cfg);
        var ctx = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration("conduct_and_trace", check, default, default)
        };
        var r = await check.CheckHealthAsync(ctx);

        r.Status.Should().Be(HealthStatus.Healthy);
        r.Data.ContainsKey("topReasons").Should().BeFalse();
    }
}
