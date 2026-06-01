using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the bounded rolling window
/// surfaced via <see cref="ConductAndTraceTelemetry.WindowedSnapshot"/>.
/// Skipped is excluded; only Published / Failed enter the buffer.
/// Clock-free (windowed by attempt count, not time).
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceTelemetryWindowTests
{
    [Fact]
    public void Empty_Window_Has_Zero_Ratio()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Capacity.Should().Be(ConductAndTraceTelemetry.WindowCapacity);
        w.Size.Should().Be(0);
        w.Failed.Should().Be(0);
        w.FailureRatio.Should().Be(0.0);
    }

    [Fact]
    public void Skipped_Does_Not_Enter_Window()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 100; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Skipped, null);
        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(0);
        w.Failed.Should().Be(0);
    }

    [Fact]
    public void Window_Tracks_Last_N_Published_And_Failed()
    {
        ConductAndTraceTelemetry.ResetForTests();
        // Fill exactly to capacity: 32 Failed then 32 Published → ratio 50%
        for (var i = 0; i < 32; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);
        for (var i = 0; i < 32; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(ConductAndTraceTelemetry.WindowCapacity);
        w.Failed.Should().Be(32);
        w.FailureRatio.Should().BeApproximately(0.50, 1e-9);
    }

    [Fact]
    public void Historic_Spikes_Scroll_Off_As_System_Recovers()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        // Saturate with failures first.
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);
        ConductAndTraceTelemetry.WindowedSnapshot().FailureRatio.Should().Be(1.0);

        // Now record `cap` clean publishes — every old failure must scroll off.
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(cap);
        w.Failed.Should().Be(0,
            "all historic failures must have scrolled out of the bounded window");
        w.FailureRatio.Should().Be(0.0);
    }

    [Fact]
    public void All_Time_Tally_Survives_Beyond_Window_Capacity()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        for (var i = 0; i < cap + 10; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);

        var s = ConductAndTraceTelemetry.Snapshot();
        s.Failed.Should().Be(cap + 10,
            "all-time counters are NOT bounded — only the rolling window is");
        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(cap);
        w.Failed.Should().Be(cap);
    }

    [Fact]
    public async Task HealthCheck_Uses_Window_By_Default()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        // Saturate failures, then scroll them off with clean publishes.
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var cfg = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>
            {
                [ConductAndTraceHealthCheck.WarmupAttemptsKey] = "1",
            })
            .Build();
        var check = new ConductAndTraceHealthCheck(cfg);
        var ctx = new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext
        {
            Registration = new Microsoft.Extensions.Diagnostics.HealthChecks
                .HealthCheckRegistration("c", check, default, default)
        };
        var r = await check.CheckHealthAsync(ctx);

        r.Status.Should().Be(Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Healthy,
            "windowed view must show 0% even though all-time is 50%");
        r.Data["scope"].Should().Be("window");
    }

    [Fact]
    public async Task HealthCheck_AllTime_Mode_Reports_Cumulative_Ratio()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var cfg = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>
            {
                [ConductAndTraceHealthCheck.UseRollingWindowKey] = "false",
                [ConductAndTraceHealthCheck.WarmupAttemptsKey]   = "1",
            })
            .Build();
        var check = new ConductAndTraceHealthCheck(cfg);
        var ctx = new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext
        {
            Registration = new Microsoft.Extensions.Diagnostics.HealthChecks
                .HealthCheckRegistration("c", check, default, default)
        };
        var r = await check.CheckHealthAsync(ctx);

        r.Status.Should().Be(
            Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy,
            "all-time view must reflect the cumulative 50% ratio");
        r.Data["scope"].Should().Be("all-time");
        ((double)r.Data["failureRatio"]).Should().BeApproximately(0.50, 1e-9);
    }
}
