using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using FluentAssertions;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 close-out — pins the OTel observable gauges
/// that complete the Conduct-and-Trace metrics surface so dashboards
/// can graph the rolling-window failure ratio, window size, and
/// distinct-reasons cardinality without scraping /diagnostics.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceObservableGaugesTests
{
    private sealed class GaugeSink : IDisposable
    {
        public readonly Dictionary<string, double> Last = new();
        public readonly MeterListener Listener;

        public GaugeSink()
        {
            Listener = new MeterListener
            {
                InstrumentPublished = (instrument, l) =>
                {
                    if (instrument.Meter.Name == ConductAndTraceTelemetry.MeterName
                        && instrument.GetType().Name.StartsWith("ObservableGauge"))
                    {
                        l.EnableMeasurementEvents(instrument);
                    }
                }
            };
            Listener.SetMeasurementEventCallback<long>(
                (i, m, _, _) => Last[i.Name] = m);
            Listener.SetMeasurementEventCallback<double>(
                (i, m, _, _) => Last[i.Name] = m);
            Listener.Start();
        }

        public void Sample()
        {
            Last.Clear();
            Listener.RecordObservableInstruments();
        }

        public void Dispose() => Listener.Dispose();
    }

    [Fact]
    public void Empty_State_Reports_Zero_Window_And_Zero_Reasons()
    {
        ConductAndTraceTelemetry.ResetForTests();
        using var live = new GaugeSink();
        live.Sample();

        live.Last["bharat.conduct_and_trace.window.size"].Should().Be(0);
        live.Last["bharat.conduct_and_trace.window.failure_ratio"].Should().Be(0);
        live.Last["bharat.conduct_and_trace.failures.distinct_reasons"].Should().Be(0);
    }

    [Fact]
    public void Window_Size_And_Failure_Ratio_Track_Recorded_Outcomes()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 8; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);
        for (var i = 0; i < 2; i++)
            ConductAndTraceTelemetry.RecordFailure("HttpRequestException");

        using var sink = new GaugeSink();
        sink.Sample();

        sink.Last["bharat.conduct_and_trace.window.size"].Should().Be(10);
        sink.Last["bharat.conduct_and_trace.window.failure_ratio"]
            .Should().BeApproximately(0.20, 1e-9);
    }

    [Fact]
    public void Distinct_Failure_Reasons_Tracks_All_Time_Cardinality()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("A");
        ConductAndTraceTelemetry.RecordFailure("A");
        ConductAndTraceTelemetry.RecordFailure("B");
        ConductAndTraceTelemetry.RecordFailure("C");

        using var sink = new GaugeSink();
        sink.Sample();

        sink.Last["bharat.conduct_and_trace.failures.distinct_reasons"].Should().Be(3);
    }

    [Fact]
    public void Window_Failure_Ratio_Recovers_As_Failures_Scroll_Off()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        // Saturate with failures, then push them out with cap successes.
        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordFailure("X");

        using var sink = new GaugeSink();
        sink.Sample();
        sink.Last["bharat.conduct_and_trace.window.failure_ratio"].Should().Be(1.0);

        for (var i = 0; i < cap; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        sink.Sample();
        sink.Last["bharat.conduct_and_trace.window.size"].Should().Be(cap);
        sink.Last["bharat.conduct_and_trace.window.failure_ratio"].Should().Be(0.0);
    }
}
