using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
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
/// BNOS Phase I §H-4 follow-up — pins the
/// <see cref="ConductAndTraceTelemetry"/> emission contract:
/// every <c>ExecuteAsync</c> emits exactly one
/// <c>bharat.conduct_and_trace.executions</c> increment tagged with the
/// outcome, and <c>bharat.conduct_and_trace.traces.written</c> samples
/// only on the Published path.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceTelemetryTests
{
    private static readonly Guid PlanId = Guid.Parse("99999999-9999-9999-9999-999999999999");
    private static readonly Guid JobId  = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static ExperiencePlan SampleExperiencePlan() =>
        new(
            PlanId: "tel_plan_1",
            StyleProfileName: "Hollywood",
            ExecutionSlots: Array.Empty<ExecutionSlot>(),
            Shots: Array.Empty<Shot>(),
            ConversationSchedule: null,
            TotalDurationSeconds: 0);

    private static ConductAndTraceRequest BuildRequest() =>
        new(
            Conduct: new ConductionRequest(
                Plan:  TestNarrativePlanBuilder.Linear("tel_plan_1"),
                Beats: TestNarrativePlanBuilder.SimpleBeats(),
                StyleProfileName: "Hollywood"),
            NarrativePlanId: PlanId,
            JobId: JobId);

    private static IConfiguration ConfigWith(bool publishEnabled) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ConductAndTraceWorkflow.PublishEnabledKey] = publishEnabled ? "true" : "false"
        }).Build();

    /// <summary>
    /// Captures a single instrument's measurements during a delegate's
    /// execution. Filters by name so unrelated meters in the process do
    /// not pollute the assertion set.
    /// </summary>
    private sealed record Sample(double Value, IReadOnlyDictionary<string, object?> Tags);

    private static async Task<IReadOnlyList<Sample>> CaptureAsync(
        string instrumentName, Func<Task> body)
    {
        var sink = new ConcurrentBag<Sample>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (inst, l) =>
            {
                if (inst.Meter.Name == ConductAndTraceTelemetry.MeterName &&
                    inst.Name == instrumentName)
                {
                    l.EnableMeasurementEvents(inst);
                }
            }
        };
        listener.SetMeasurementEventCallback<long>((inst, value, tags, _) =>
        {
            var dict = new Dictionary<string, object?>(tags.Length);
            for (var i = 0; i < tags.Length; i++) dict[tags[i].Key] = tags[i].Value;
            sink.Add(new Sample(value, dict));
        });
        listener.Start();

        await body().ConfigureAwait(false);

        listener.Dispose();
        return sink.ToArray();
    }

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
    public async Task Skipped_Path_Emits_Counter_With_Skipped_Tag_And_No_Histogram()
    {
        var wf = Build(ConfigWith(false));

        var counts = await CaptureAsync("bharat.conduct_and_trace.executions",
            () => wf.ExecuteAsync(BuildRequest()));
        var hist = await CaptureAsync("bharat.conduct_and_trace.traces.written",
            () => wf.ExecuteAsync(BuildRequest()));

        counts.Should().HaveCount(1);
        counts[0].Value.Should().Be(1);
        counts[0].Tags[ConductAndTraceTelemetry.OutcomeTag].Should().Be("Skipped");
        hist.Should().BeEmpty("histogram must not sample on Skipped");
    }

    [Fact]
    public async Task Published_Path_Emits_Counter_And_Histogram_With_Written_Value()
    {
        var wf = Build(ConfigWith(true), writtenForCall: () => 42);

        var counts = await CaptureAsync("bharat.conduct_and_trace.executions",
            () => wf.ExecuteAsync(BuildRequest()));
        var hist = await CaptureAsync("bharat.conduct_and_trace.traces.written",
            () => wf.ExecuteAsync(BuildRequest()));

        counts.Should().HaveCount(1);
        counts[0].Value.Should().Be(1);
        counts[0].Tags[ConductAndTraceTelemetry.OutcomeTag].Should().Be("Published");

        hist.Should().HaveCount(1);
        hist[0].Value.Should().Be(42);
        hist[0].Tags[ConductAndTraceTelemetry.OutcomeTag].Should().Be("Published");
    }

    [Fact]
    public async Task Failed_Path_Emits_Counter_With_Failed_Tag_And_No_Histogram()
    {
        var wf = Build(ConfigWith(true),
            publisherException: new InvalidOperationException("upstream blew up"));

        var counts = await CaptureAsync("bharat.conduct_and_trace.executions",
            () => wf.ExecuteAsync(BuildRequest()));
        var hist = await CaptureAsync("bharat.conduct_and_trace.traces.written",
            () => wf.ExecuteAsync(BuildRequest()));

        counts.Should().HaveCount(1);
        counts[0].Value.Should().Be(1);
        counts[0].Tags[ConductAndTraceTelemetry.OutcomeTag].Should().Be("Failed");
        hist.Should().BeEmpty("histogram must not sample on Failed");
    }

    [Fact]
    public async Task Conduct_Failure_Bubbles_And_Emits_No_Telemetry()
    {
        var conductor = new StubConductor(throwInstead: new InvalidOperationException("boom"));
        var publisher = new StubPublisher();
        var wf = new ConductAndTraceWorkflow(
            conductor, publisher,
            new DeterministicNarrativePlanIdMint(),
            ConfigWith(true), NullLogger<ConductAndTraceWorkflow>.Instance);

        var counts = await CaptureAsync("bharat.conduct_and_trace.executions",
            async () =>
            {
                Func<Task> act = () => wf.ExecuteAsync(BuildRequest());
                await act.Should().ThrowAsync<InvalidOperationException>();
            });

        counts.Should().BeEmpty(
            "conductor failure short-circuits before telemetry emission");
    }

    [Fact]
    public void Telemetry_Surface_Is_Stable_And_Discoverable()
    {
        ConductAndTraceTelemetry.MeterName.Should().Be("bharat.orchestrator.conduct_and_trace");
        ConductAndTraceTelemetry.OutcomeTag.Should().Be("outcome");
        ConductAndTraceTelemetry.Executions.Name.Should().Be("bharat.conduct_and_trace.executions");
        ConductAndTraceTelemetry.TracesWritten.Name.Should().Be("bharat.conduct_and_trace.traces.written");
        ConductAndTraceTelemetry.Meter.Name.Should().Be(ConductAndTraceTelemetry.MeterName);
    }
}
