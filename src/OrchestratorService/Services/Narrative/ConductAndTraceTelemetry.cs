using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Diagnostics.Metrics;

namespace OrchestratorService.Services.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — observability surface for
/// <see cref="ConductAndTraceWorkflow"/>.
///
/// <para>
/// Pure metric instruments (System.Diagnostics.Metrics; same pattern as
/// <c>MultiverseTelemetry</c>). The workflow records exactly one counter
/// increment per execution (tagged by outcome) plus a histogram sample
/// when the publisher actually ran. No IO is performed by this class —
/// callers hand it values; OTel exporters consume them.
/// </para>
///
/// <para>
/// SLI surface: counts (Skipped / Published / Failed) give a per-process
/// rate of side-path health; the <c>traces.written</c> histogram tells
/// operators whether successful publishes are actually carrying payload.
/// Both are §I-2 / §I-4 clean (no clock, no random, no shared mutable
/// state on the read path).
/// </para>
///
/// <para>
/// Locks honoured: ADR-0010 (no write-path change), ADR-0012 (chokepoint
/// untouched), §K rule #5 (no shadow path \u2014 instruments only observe
/// the existing workflow).
/// </para>
/// </summary>
public static class ConductAndTraceTelemetry
{
    public const string MeterName = "bharat.orchestrator.conduct_and_trace";

    public static readonly Meter Meter = new(MeterName, "1.0.0");

    /// <summary>
    /// Tag key for the publish outcome (string form of
    /// <see cref="AudienceTracePublishOutcome"/>: <c>"Skipped"</c> /
    /// <c>"Published"</c> / <c>"Failed"</c>). Stable identifier consumed
    /// by dashboards.
    /// </summary>
    public const string OutcomeTag = "outcome";

    /// <summary>
    /// Counter \u2014 total workflow executions, tagged by
    /// <see cref="OutcomeTag"/>. Exactly one increment per
    /// <c>ExecuteAsync</c> success.
    /// </summary>
    public static readonly Counter<long> Executions =
        Meter.CreateCounter<long>(
            name: "bharat.conduct_and_trace.executions",
            unit: "{calls}",
            description: "Workflow executions tagged by audience-trace publish outcome.");

    /// <summary>
    /// Histogram \u2014 traces actually written per <i>Published</i> outcome.
    /// Recorded only when the publisher returned successfully (Skipped /
    /// Failed do not sample).
    /// </summary>
    public static readonly Histogram<long> TracesWritten =
        Meter.CreateHistogram<long>(
            name: "bharat.conduct_and_trace.traces.written",
            unit: "{rows}",
            description: "Audience-trace rows persisted on Published outcomes.");

    /// <summary>
    /// Counter \u2014 failures bucketed by short reason label
    /// (typically the exception type name). Tagged
    /// <c>reason</c>. Cardinality is bounded in practice by the small
    /// number of distinct exception types the publisher can throw.
    /// </summary>
    public static readonly Counter<long> FailuresByReason =
        Meter.CreateCounter<long>(
            name: "bharat.conduct_and_trace.failures.by_reason",
            unit: "{failures}",
            description: "Failed-publish counts tagged by short reason label (typically exception type).");

    // ── Observable gauges ────────────────────────────────────────────
    //
    // The instruments above are *event* shapes (Counter / Histogram).
    // The pieces below complete the OTel surface for state that is
    // bounded but not event-emitted: rolling-window size, rolling-window
    // failure ratio, and the cardinality of the all-time reason map.
    // Sampled at collection time directly from the in-process snapshot
    // — no clock, no random, no IO. Pure §I-2 / §I-4.

    /// <summary>
    /// Observable gauge — number of publish ATTEMPTS currently
    /// resident in the bounded rolling window (0..<see cref="WindowCapacity"/>).
    /// </summary>
    public static readonly ObservableGauge<long> WindowSize =
        Meter.CreateObservableGauge<long>(
            name: "bharat.conduct_and_trace.window.size",
            observeValue: () => ConductAndTraceTelemetry.WindowedSnapshot().Size,
            unit: "{attempts}",
            description: "Publish attempts currently resident in the rolling window.");

    /// <summary>
    /// Observable gauge — Failed / Size for the rolling window
    /// (0..1). Empty window emits 0. The same SLI the health check
    /// consumes when UseRollingWindow is true.
    /// </summary>
    public static readonly ObservableGauge<double> WindowFailureRatio =
        Meter.CreateObservableGauge<double>(
            name: "bharat.conduct_and_trace.window.failure_ratio",
            observeValue: () => ConductAndTraceTelemetry.WindowedSnapshot().FailureRatio,
            unit: "1",
            description: "Failed/Size over the rolling window of publish attempts.");

    /// <summary>
    /// Observable gauge — number of distinct failure reasons in the
    /// all-time reason map. Useful for spotting fan-out incidents
    /// (a single reason staying flat vs. many new reasons appearing).
    /// </summary>
    public static readonly ObservableGauge<long> DistinctFailureReasons =
        Meter.CreateObservableGauge<long>(
            name: "bharat.conduct_and_trace.failures.distinct_reasons",
            observeValue: () => (long)ConductAndTraceTelemetry.Snapshot().FailuresByReason.Count,
            unit: "{reasons}",
            description: "Distinct failure-reason buckets currently populated (all-time).");

    // \u2500\u2500 In-process snapshot store \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500
    //
    // Mirrors the MultiverseTelemetry pattern: the OTel Meter feeds the
    // production pipeline; this rolling tally feeds the diagnostics
    // endpoint so the Cinematic IDE soak panel can render a live SLI
    // without a collector hop. Lock-free reads (Interlocked.Read).

    private static long _executions;
    private static long _skipped;
    private static long _published;
    private static long _failed;
    private static long _publishedTracesSum;

    // \u2500\u2500 Bounded rolling window over publish ATTEMPTS \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500
    //
    // Captures the most recent N (default 64) Published/Failed events in
    // a circular buffer so historic failure spikes can scroll off as the
    // system recovers. Skipped is intentionally excluded \u2014 the gate is
    // off in those executions, so failure isn't possible. Clock-free
    // (windowed by attempt count, not time): deterministic under test.

    /// <summary>
    /// Default cap on the size of the <c>TopFailureReasons</c> list
    /// surfaced on snapshots and health-probe payloads. Keeps the wire
    /// shape bounded even if the failure cardinality grows.
    /// </summary>
    public const int TopReasonsLimit = 5;

    /// <summary>
    /// Returns the top <paramref name="limit"/> reasons from
    /// <paramref name="reasons"/> sorted by count descending then
    /// ordinal-ascending key (deterministic; clock-free; §I-2 / §I-4
    /// clean). Each entry's <see cref="ConductAndTraceReasonCount.Share"/>
    /// is computed against the sum of ALL counts in the input map
    /// (NOT just the trimmed Top-N), so shares are stable as the
    /// list is truncated. Empty input or non-positive limit returns
    /// an empty list.
    /// </summary>
    public static IReadOnlyList<ConductAndTraceReasonCount> ComputeTopReasons(
        IReadOnlyDictionary<string, long> reasons, int limit = TopReasonsLimit)
    {
        if (reasons is null || reasons.Count == 0 || limit <= 0)
            return Array.Empty<ConductAndTraceReasonCount>();

        long total = 0;
        foreach (var v in reasons.Values) total += v;
        var denom = total <= 0 ? 1.0 : (double)total;

        return reasons
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(limit)
            .Select(kv => new ConductAndTraceReasonCount(kv.Key, kv.Value, kv.Value / denom))
            .ToArray();
    }

    /// <summary>Capacity of the rolling outcome window.</summary>
    public const int WindowCapacity = 64;

    private static readonly object _windowLock = new();
    // null  = published attempt; non-null = failed attempt with that reason label.
    private static readonly string?[] _windowReason = new string?[WindowCapacity];
    private static int  _windowSize;          // 0..WindowCapacity
    private static int  _windowHead;          // index of next write
    private static long _windowFailedCount;   // count of non-null entries in [0, _windowSize)
    // Per-reason tally of CURRENTLY-RESIDENT failed entries in the window.
    // Updated on insert (+1) and on eviction (-1, removing the key when the
    // bucket hits zero) so the map matches the live circular buffer.
    private static readonly Dictionary<string, long> _windowReasonCounts =
        new(StringComparer.Ordinal);

    // Per-reason failure counts (bounded cardinality in practice).
    private static readonly object _reasonsLock = new();
    private static readonly Dictionary<string, long> _failuresByReason =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Records a single Failed outcome with a short reason label
    /// (typically the exception type name, e.g. <c>HttpRequestException</c>).
    /// Bumps the per-reason counter and the OTel side-channel; also
    /// delegates to <see cref="RecordOutcome"/> for the standard
    /// outcome counters / window. Pure: no IO, no clock.
    /// </summary>
    public static void RecordFailure(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            reason = "Unknown";
        lock (_reasonsLock)
        {
            _failuresByReason.TryGetValue(reason, out var prior);
            _failuresByReason[reason] = prior + 1;
        }
        FailuresByReason.Add(1, new KeyValuePair<string, object?>("reason", reason));
        RecordOutcomeCore(AudienceTracePublishOutcome.Failed, tracesWritten: null, reason: reason);
    }

    /// <summary>
    /// Records exactly one execution outcome plus, when the publisher
    /// actually ran, the row count it wrote. Pure: no IO, no clock.
    /// Called by <see cref="ConductAndTraceWorkflow"/> immediately
    /// before each return path.
    /// </summary>
    public static void RecordOutcome(AudienceTracePublishOutcome outcome, long? tracesWritten)
        => RecordOutcomeCore(outcome, tracesWritten, reason: null);

    private static void RecordOutcomeCore(
        AudienceTracePublishOutcome outcome,
        long? tracesWritten,
        string? reason)
    {
        Interlocked.Increment(ref _executions);
        switch (outcome)
        {
            case AudienceTracePublishOutcome.Skipped:   Interlocked.Increment(ref _skipped);   break;
            case AudienceTracePublishOutcome.Published: Interlocked.Increment(ref _published); break;
            case AudienceTracePublishOutcome.Failed:    Interlocked.Increment(ref _failed);    break;
        }
        if (tracesWritten.HasValue)
            Interlocked.Add(ref _publishedTracesSum, tracesWritten.Value);

        // Window: only Published / Failed are attempts.
        if (outcome is AudienceTracePublishOutcome.Published
                    or AudienceTracePublishOutcome.Failed)
        {
            var isFailed = outcome == AudienceTracePublishOutcome.Failed;
            // Failed entries always carry a non-null reason label so the
            // window's Dictionary keys are well-defined. Default reasons that
            // bypassed RecordFailure (legacy / direct callers) to "Unknown".
            var entryReason = isFailed
                ? (string.IsNullOrWhiteSpace(reason) ? "Unknown" : reason)
                : null;
            lock (_windowLock)
            {
                if (_windowSize == WindowCapacity)
                {
                    // Evicting the entry currently at _windowHead.
                    var evicted = _windowReason[_windowHead];
                    if (evicted is not null)
                    {
                        _windowFailedCount--;
                        if (_windowReasonCounts.TryGetValue(evicted, out var prior))
                        {
                            if (prior <= 1) _windowReasonCounts.Remove(evicted);
                            else            _windowReasonCounts[evicted] = prior - 1;
                        }
                    }
                }
                else
                {
                    _windowSize++;
                }
                _windowReason[_windowHead] = entryReason;
                if (entryReason is not null)
                {
                    _windowFailedCount++;
                    _windowReasonCounts.TryGetValue(entryReason, out var prior);
                    _windowReasonCounts[entryReason] = prior + 1;
                }
                _windowHead = (_windowHead + 1) % WindowCapacity;
            }
        }

        // OTel side-channel.
        var tag = new KeyValuePair<string, object?>(OutcomeTag, outcome.ToString());
        Executions.Add(1, tag);
        if (tracesWritten.HasValue)
            TracesWritten.Record(tracesWritten.Value, tag);
    }

    /// <summary>
    /// Returns a point-in-time snapshot of the rolling counters. Cheap;
    /// safe to call from a controller. The snapshot is a copy \u2014 callers
    /// cannot mutate live state.
    /// </summary>
    public static ConductAndTraceTelemetrySnapshot Snapshot()
    {
        var exec = Interlocked.Read(ref _executions);
        var sk   = Interlocked.Read(ref _skipped);
        var pub  = Interlocked.Read(ref _published);
        var fail = Interlocked.Read(ref _failed);
        var sum  = Interlocked.Read(ref _publishedTracesSum);

        Dictionary<string, long> reasons;
        lock (_reasonsLock)
        {
            reasons = new Dictionary<string, long>(_failuresByReason, StringComparer.Ordinal);
        }

        var avg = pub == 0 ? 0.0 : (double)sum / pub;
        return new ConductAndTraceTelemetrySnapshot(
            Executions: exec,
            Skipped:    sk,
            Published:  pub,
            Failed:     fail,
            TotalTracesWritten:        sum,
            AverageTracesPerPublished: avg,
            FailuresByReason:          reasons,
            TopFailureReasons:         ComputeTopReasons(reasons));
    }

    /// <summary>Test-only \u2014 clears the in-process snapshot. Does not touch OTel.</summary>
    public static void ResetForTests()
    {
        Interlocked.Exchange(ref _executions, 0);
        Interlocked.Exchange(ref _skipped, 0);
        Interlocked.Exchange(ref _published, 0);
        Interlocked.Exchange(ref _failed, 0);
        Interlocked.Exchange(ref _publishedTracesSum, 0);
        lock (_windowLock)
        {
            Array.Clear(_windowReason, 0, WindowCapacity);
            _windowSize = 0;
            _windowHead = 0;
            _windowFailedCount = 0;
            _windowReasonCounts.Clear();
        }
        lock (_reasonsLock)
        {
            _failuresByReason.Clear();
        }
    }

    /// <summary>
    /// Returns the bounded rolling window over the most recent
    /// <see cref="WindowCapacity"/> publish attempts (Skipped is
    /// excluded). The denominator is <c>Size</c>; <c>Failed</c> is the
    /// count of failed entries currently in the window. Empty window
    /// returns <c>FailureRatio = 0</c>.
    /// </summary>
    public static ConductAndTraceWindowedSnapshot WindowedSnapshot()
    {
        long size, failed;
        Dictionary<string, long> reasons;
        lock (_windowLock)
        {
            size    = _windowSize;
            failed  = _windowFailedCount;
            reasons = new Dictionary<string, long>(_windowReasonCounts, StringComparer.Ordinal);
        }
        var ratio = size == 0 ? 0.0 : (double)failed / size;
        return new ConductAndTraceWindowedSnapshot(
            Capacity: WindowCapacity,
            Size:     size,
            Failed:   failed,
            FailureRatio:    ratio,
            FailureReasons:  reasons,
            TopFailureReasons: ComputeTopReasons(reasons));
    }
}

/// <summary>
/// BNOS Phase I §H-4 follow-up \u2014 bounded rolling-window snapshot of
/// the most recent publish attempts. <see cref="Skipped"/> executions
/// are excluded from the window. Wire-stable: only ADD fields in
/// future revisions.
/// </summary>
public sealed record ConductAndTraceWindowedSnapshot(
    int Capacity,
    long Size,
    long Failed,
    double FailureRatio,
    IReadOnlyDictionary<string, long> FailureReasons,
    IReadOnlyList<ConductAndTraceReasonCount> TopFailureReasons);

/// <summary>
/// BNOS Phase I §H-4 follow-up — point-in-time snapshot of the
/// Conduct-and-Trace workflow counters. Wire-stable: only ADD fields
/// in future revisions.
/// </summary>
public sealed record ConductAndTraceTelemetrySnapshot(
    long Executions,
    long Skipped,
    long Published,
    long Failed,
    long TotalTracesWritten,
    double AverageTracesPerPublished,
    IReadOnlyDictionary<string, long> FailuresByReason,
    IReadOnlyList<ConductAndTraceReasonCount> TopFailureReasons);

/// <summary>
/// BNOS Phase I §H-4 follow-up — ordered (Reason, Count, Share)
/// triple used by the Top-N failure-reason surface on snapshots and
/// health probes. <c>Share</c> is the fraction of in-scope failures
/// attributable to <c>Reason</c> in [0, 1]; the sum of shares across
/// the FULL reason map is always 1 when failures exist (the trimmed
/// Top-N may sum to less than 1).
/// </summary>
public sealed record ConductAndTraceReasonCount(
    string Reason,
    long Count,
    double Share);
