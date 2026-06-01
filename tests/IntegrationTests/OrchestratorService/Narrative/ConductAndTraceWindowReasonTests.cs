using FluentAssertions;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pins the per-reason breakdown
/// surfaced inside the bounded rolling window via
/// <see cref="ConductAndTraceWindowedSnapshot.FailureReasons"/>.
/// The map tracks reasons for failures CURRENTLY RESIDENT in the
/// window (so it shrinks as failed entries scroll off behind a
/// recovery), independent of the all-time
/// <see cref="ConductAndTraceTelemetrySnapshot.FailuresByReason"/>
/// tally which only ever grows.
/// </summary>
[Collection("ConductAndTraceTelemetrySnapshot")]
public sealed class ConductAndTraceWindowReasonTests
{
    [Fact]
    public void Empty_Window_Has_Empty_Reasons_Map()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.FailureReasons.Should().NotBeNull();
        w.FailureReasons.Should().BeEmpty();
    }

    [Fact]
    public void Published_Outcomes_Do_Not_Add_Window_Reasons()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 5; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(5);
        w.Failed.Should().Be(0);
        w.FailureReasons.Should().BeEmpty();
    }

    [Fact]
    public void Skipped_Outcomes_Do_Not_Touch_Window_Reasons()
    {
        ConductAndTraceTelemetry.ResetForTests();
        for (var i = 0; i < 100; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Skipped, null);

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(0);
        w.FailureReasons.Should().BeEmpty();
    }

    [Fact]
    public void RecordFailure_Buckets_Reasons_In_Window()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("HttpRequestException");
        ConductAndTraceTelemetry.RecordFailure("TimeoutException");
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(4);
        w.Failed.Should().Be(3);
        w.FailureReasons.Should().HaveCount(2);
        w.FailureReasons["HttpRequestException"].Should().Be(2);
        w.FailureReasons["TimeoutException"].Should().Be(1);
    }

    [Fact]
    public void Direct_RecordOutcome_Failed_Defaults_Window_Reason_To_Unknown()
    {
        ConductAndTraceTelemetry.ResetForTests();
        // Legacy / direct callers that go through RecordOutcome (no reason
        // label) must still produce a well-defined dictionary key so the
        // window's totals reconcile with Failed.
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Failed, null);

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Failed.Should().Be(2);
        w.FailureReasons.Should().HaveCount(1);
        w.FailureReasons["Unknown"].Should().Be(2);
    }

    [Fact]
    public void Eviction_Decrements_Window_Reason_Count()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        // Fill window: 1 failure ("A") + (cap-1) successes.
        ConductAndTraceTelemetry.RecordFailure("A");
        for (var i = 0; i < cap - 1; i++)
            ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        ConductAndTraceTelemetry.WindowedSnapshot().FailureReasons["A"].Should().Be(1);

        // Push the "A" entry out by appending one more attempt.
        ConductAndTraceTelemetry.RecordOutcome(AudienceTracePublishOutcome.Published, 1);

        var w = ConductAndTraceTelemetry.WindowedSnapshot();
        w.Size.Should().Be(cap);
        w.Failed.Should().Be(0);
        w.FailureReasons.Should().NotContainKey("A",
            "the only A entry was evicted and its bucket should have been removed");
    }

    [Fact]
    public void Eviction_That_Empties_A_Reason_Removes_Key_But_Keeps_Others()
    {
        ConductAndTraceTelemetry.ResetForTests();
        var cap = ConductAndTraceTelemetry.WindowCapacity;

        // Window contents: [A] then (cap-1) of [B].
        ConductAndTraceTelemetry.RecordFailure("A");
        for (var i = 0; i < cap - 1; i++)
            ConductAndTraceTelemetry.RecordFailure("B");

        var before = ConductAndTraceTelemetry.WindowedSnapshot();
        before.FailureReasons["A"].Should().Be(1);
        before.FailureReasons["B"].Should().Be(cap - 1);

        // One more B evicts the lone A.
        ConductAndTraceTelemetry.RecordFailure("B");

        var after = ConductAndTraceTelemetry.WindowedSnapshot();
        after.Size.Should().Be(cap);
        after.Failed.Should().Be(cap);
        after.FailureReasons.Should().NotContainKey("A");
        after.FailureReasons["B"].Should().Be(cap);
    }

    [Fact]
    public void WindowedSnapshot_Returns_A_Copy_Not_A_View()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("X");
        var first = ConductAndTraceTelemetry.WindowedSnapshot().FailureReasons;

        ConductAndTraceTelemetry.RecordFailure("X");
        ConductAndTraceTelemetry.RecordFailure("Y");

        first.Should().HaveCount(1);
        first["X"].Should().Be(1, "windowed snapshot must be a point-in-time copy");

        var second = ConductAndTraceTelemetry.WindowedSnapshot().FailureReasons;
        second.Should().HaveCount(2);
        second["X"].Should().Be(2);
        second["Y"].Should().Be(1);
    }

    [Fact]
    public void ResetForTests_Clears_Window_Reasons()
    {
        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.RecordFailure("Whatever");
        ConductAndTraceTelemetry.WindowedSnapshot().FailureReasons.Should().HaveCount(1);

        ConductAndTraceTelemetry.ResetForTests();
        ConductAndTraceTelemetry.WindowedSnapshot().FailureReasons.Should().BeEmpty();
    }
}
