using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the failure-ratio SLI surfaced
/// by <see cref="ConductAndTraceHealthCheck"/>. Below warmup the check
/// is always Healthy; above warmup it transitions Healthy → Degraded
/// → Unhealthy at the configured ratios.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceHealthCheckTests
{
    private static IConfiguration ConfigWith(
        long? warmup = null, double? degraded = null, double? unhealthy = null)
    {
        var data = new Dictionary<string, string?>();
        if (warmup.HasValue)
            data[ConductAndTraceHealthCheck.WarmupAttemptsKey] = warmup.Value.ToString();
        if (degraded.HasValue)
            data[ConductAndTraceHealthCheck.DegradedThresholdKey] = degraded.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (unhealthy.HasValue)
            data[ConductAndTraceHealthCheck.UnhealthyThresholdKey] = unhealthy.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new ConfigurationBuilder().AddInMemoryCollection(data).Build();
    }

    private static async Task<HealthCheckResult> CheckAsync(IConfiguration cfg)
    {
        var check = new ConductAndTraceHealthCheck(cfg);
        var ctx = new HealthCheckContext
        {
            Registration = new HealthCheckRegistration("conduct_and_trace", check, default, default)
        };
        return await check.CheckHealthAsync(ctx);
    }

    [Fact]
    public async Task Empty_State_Is_Healthy()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var r = await CheckAsync(ConfigWith());
        r.Status.Should().Be(HealthStatus.Healthy);
        r.Data["attempts"].Should().Be(0L);
    }

    [Fact]
    public async Task Below_Warmup_Stays_Healthy_Even_With_Failures()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);

        var r = await CheckAsync(ConfigWith(warmup: 5));
        r.Status.Should().Be(HealthStatus.Healthy);
        r.Description.Should().Contain("warmup");
    }

    [Fact]
    public async Task Skipped_Excluded_From_Denominator()
    {
        ConductAndTraceTelemetry.ResetForTests();
        // 100 Skipped, 5 Published, 0 Failed → ratio 0/5 = 0 → Healthy
        for (var i = 0; i < 100; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Skipped, null);
        for (var i = 0; i < 5; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var r = await CheckAsync(ConfigWith(warmup: 1));
        r.Status.Should().Be(HealthStatus.Healthy);
        r.Data["attempts"].Should().Be(5L);
        r.Data["failureRatio"].Should().Be(0.0);
    }

    [Fact]
    public async Task At_Or_Above_Degraded_Threshold_Reports_Degraded()
    {
        ConductAndTraceTelemetry.ResetForTests();
        // 8 Published + 2 Failed = 20% → Degraded (default 10%, default Unhealthy 50%)
        for (var i = 0; i < 8; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        for (var i = 0; i < 2; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);

        var r = await CheckAsync(ConfigWith(warmup: 1));
        r.Status.Should().Be(HealthStatus.Degraded);
        ((double)r.Data["failureRatio"]).Should().BeApproximately(0.20, 1e-9);
    }

    [Fact]
    public async Task At_Or_Above_Unhealthy_Threshold_Reports_Unhealthy()
    {
        ConductAndTraceTelemetry.ResetForTests();
        // 4 Published + 6 Failed = 60% → Unhealthy
        for (var i = 0; i < 4; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        for (var i = 0; i < 6; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);

        var r = await CheckAsync(ConfigWith(warmup: 1));
        r.Status.Should().Be(HealthStatus.Unhealthy);
        ((double)r.Data["failureRatio"]).Should().BeApproximately(0.60, 1e-9);
    }

    [Fact]
    public async Task Configurable_Thresholds_Take_Effect()
    {
        ConductAndTraceTelemetry.ResetForTests();
        // 8 Published + 2 Failed = 20% — but raise degraded to 30% → Healthy
        for (var i = 0; i < 8; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        for (var i = 0; i < 2; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);

        var r = await CheckAsync(ConfigWith(warmup: 1, degraded: 0.30, unhealthy: 0.80));
        r.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public void Stable_Constants_Are_Discoverable()
    {
        ConductAndTraceHealthCheck.DegradedThresholdKey
            .Should().Be("OrchestratorService:ConductAndTrace:Health:DegradedFailureRatio");
        ConductAndTraceHealthCheck.UnhealthyThresholdKey
            .Should().Be("OrchestratorService:ConductAndTrace:Health:UnhealthyFailureRatio");
        ConductAndTraceHealthCheck.WarmupAttemptsKey
            .Should().Be("OrchestratorService:ConductAndTrace:Health:WarmupAttempts");
        ConductAndTraceHealthCheck.DegradedThresholdDefault.Should().Be(0.10);
        ConductAndTraceHealthCheck.UnhealthyThresholdDefault.Should().Be(0.50);
        ConductAndTraceHealthCheck.WarmupAttemptsDefault.Should().Be(5L);
    }
}
