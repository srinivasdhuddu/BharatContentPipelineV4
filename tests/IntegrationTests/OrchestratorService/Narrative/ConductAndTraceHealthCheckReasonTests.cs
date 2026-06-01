using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the <c>dominantReason</c> /
/// <c>dominantReasonCount</c> data fields and description suffix
/// surfaced by <see cref="ConductAndTraceHealthCheck"/>. The dominant
/// reason is derived from the active scope (window vs. all-time):
/// when health flips Degraded/Unhealthy, operators see WHICH reason
/// is driving the breach without a second roundtrip.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceHealthCheckReasonTests
{
    private static IConfiguration ConfigWith(
        long? warmup = null, bool? useWindow = null,
        double? degraded = null, double? unhealthy = null)
    {
        var data = new Dictionary<string, string?>();
        if (warmup.HasValue)
            data[ConductAndTraceHealthCheck.WarmupAttemptsKey] = warmup.Value.ToString();
        if (useWindow.HasValue)
            data[ConductAndTraceHealthCheck.UseRollingWindowKey] = useWindow.Value ? "true" : "false";
        if (degraded.HasValue)
            data[ConductAndTraceHealthCheck.DegradedThresholdKey] =
                degraded.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (unhealthy.HasValue)
            data[ConductAndTraceHealthCheck.UnhealthyThresholdKey] =
                unhealthy.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
    public async Task Empty_State_Has_No_Dominant_Reason_Field()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var r = await CheckAsync(ConfigWith());
        r.Data.ContainsKey("dominantReason").Should().BeFalse();
        r.Data.ContainsKey("dominantReasonCount").Should().BeFalse();
    }

    [Fact]
    public async Task Window_Scope_Reports_Dominant_Reason_Even_During_Warmup()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("TimeoutException");

        // warmup=99 forces Healthy/warmup; the dominant fields must still be present.
        var r = await CheckAsync(ConfigWith(warmup: 99, useWindow: true));
        r.Status.Should().Be(HealthStatus.Healthy);
        r.Data["dominantReason"].Should().Be("HttpRequestException");
        r.Data["dominantReasonCount"].Should().Be(2L);
    }

    [Fact]
    public async Task Degraded_Description_Includes_Dominant_Reason_Suffix()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 8; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        // 8 pub + 2 fail = 20% → Degraded.

        var r = await CheckAsync(ConfigWith(warmup: 1, useWindow: true));
        r.Status.Should().Be(HealthStatus.Degraded);
        r.Description.Should().Contain("HttpRequestException")
                     .And.Contain("\u00d72");
        r.Data["dominantReason"].Should().Be("HttpRequestException");
        r.Data["dominantReasonCount"].Should().Be(2L);
    }

    [Fact]
    public async Task Unhealthy_Description_Includes_Dominant_Reason_Suffix()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 4; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        for (var i = 0; i < 5; i++)
            ConductAndTraceTelemetry.RecordFailure("TimeoutException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        // 4 pub + 6 fail = 60% → Unhealthy. TimeoutException dominates.

        var r = await CheckAsync(ConfigWith(warmup: 1, useWindow: true));
        r.Status.Should().Be(HealthStatus.Unhealthy);
        r.Description.Should().Contain("TimeoutException")
                     .And.Contain("\u00d75");
        r.Data["dominantReason"].Should().Be("TimeoutException");
        r.Data["dominantReasonCount"].Should().Be(5L);
    }

    [Fact]
    public async Task All_Time_Scope_Sources_Dominant_Reason_From_Snapshot()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 4; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        ConductAndTraceTelemetry.RecordFailure("FromAllTime");
        ConductAndTraceTelemetry.RecordFailure("FromAllTime");
        ConductAndTraceTelemetry.RecordFailure("FromAllTime");

        var r = await CheckAsync(ConfigWith(warmup: 1, useWindow: false, degraded: 0.10, unhealthy: 0.99));
        r.Status.Should().Be(HealthStatus.Degraded);
        r.Data["scope"].Should().Be("all-time");
        r.Data["dominantReason"].Should().Be("FromAllTime");
        r.Data["dominantReasonCount"].Should().Be(3L);
    }

    [Fact]
    public async Task Tied_Reason_Counts_Break_Ties_By_Ordinal_Ascending_Key()
    {
        ConductAndTraceTelemetry.ResetForTests();
        // Equal counts: tie-break must pick the ordinally-smallest key
        // ("AAA" < "BBB" < "CCC") so the field is deterministic.
        ConductAndTraceTelemetry.RecordFailure("CCC");
        ConductAndTraceTelemetry.RecordFailure("AAA");
        ConductAndTraceTelemetry.RecordFailure("BBB");

        var r = await CheckAsync(ConfigWith(warmup: 99, useWindow: true));
        r.Data["dominantReason"].Should().Be("AAA");
        r.Data["dominantReasonCount"].Should().Be(1L);
    }

    [Fact]
    public async Task Healthy_With_No_Failures_Has_No_Dominant_Reason()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 10; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var r = await CheckAsync(ConfigWith(warmup: 1, useWindow: true));
        r.Status.Should().Be(HealthStatus.Healthy);
        r.Data.ContainsKey("dominantReason").Should().BeFalse();
        r.Data.ContainsKey("dominantReasonCount").Should().BeFalse();
    }

    [Fact]
    public async Task Window_Eviction_Updates_Dominant_Reason()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        // Fill with one "A" failure followed by (cap-1) successes; A dominates.
        ConductAndTraceTelemetry.RecordFailure("A");
        for (var i = 0; i < cap - 1; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var before = await CheckAsync(ConfigWith(warmup: 1, useWindow: true));
        before.Data["dominantReason"].Should().Be("A");

        // One more success evicts A; window-scope dominant reason disappears.
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var after = await CheckAsync(ConfigWith(warmup: 1, useWindow: true));
        after.Data.ContainsKey("dominantReason").Should().BeFalse(
            "the only A entry was evicted from the window");
    }
}
