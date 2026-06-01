using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SharedLibrary.Telemetry;

/// <summary>
/// LEVEL3 Phase 16 — single-line JSON request log carrying the
/// determinism envelope (jobId, stageId, seed, kernelTraceId).
///
/// Pure stateless formatter. Callers feed a fully-populated
/// <see cref="RequestEnvelope"/>; <see cref="Format"/> emits one
/// deterministic JSON line. The counter shelf is process-local but
/// behind a static API so middleware in any service can bump it
/// without taking a dependency on a logger framework.
/// </summary>
public sealed record RequestEnvelope(
    string TimestampUtc,    // ISO-8601 with "Z"
    string Service,
    string Route,
    string JobId,
    string StageId,
    long   Seed,
    string KernelTraceId,
    int    Status,
    long   DurationMs);

public static class RequestEnvelopeLogger
{
    private const string Ns = "VL.fuse.telemetry";

    private static readonly ConcurrentDictionary<string, long> _counters
        = new(StringComparer.Ordinal);

    /// <summary>
    /// Single-line UTF-8 JSON, deterministic key order. The envelope
    /// is the contract — nothing else lands on the line.
    /// </summary>
    public static string Format(RequestEnvelope env)
    {
        if (env is null) throw new ArgumentNullException(nameof(env));
        var sb = new StringBuilder(256);
        sb.Append('{');
        Write(sb, "ts",            env.TimestampUtc);  sb.Append(',');
        Write(sb, "service",       env.Service);       sb.Append(',');
        Write(sb, "route",         env.Route);         sb.Append(',');
        Write(sb, "jobId",         env.JobId);         sb.Append(',');
        Write(sb, "stageId",       env.StageId);       sb.Append(',');
        WriteNum(sb, "seed",       env.Seed);          sb.Append(',');
        Write(sb, "kernelTraceId", env.KernelTraceId); sb.Append(',');
        WriteNum(sb, "status",     env.Status);        sb.Append(',');
        WriteNum(sb, "durationMs", env.DurationMs);
        sb.Append('}');
        return sb.ToString();
    }

    /// <summary>Bump a named counter (e.g. <c>requests_total</c>,
    /// <c>freeze_total</c>). Returns the post-increment value.</summary>
    public static long Bump(string counter, long by = 1)
    {
        if (string.IsNullOrEmpty(counter)) throw new ArgumentException("counter required", nameof(counter));
        return _counters.AddOrUpdate(counter, by, (_, v) => v + by);
    }

    public static long Get(string counter)
    {
        if (string.IsNullOrEmpty(counter)) return 0;
        return _counters.TryGetValue(counter, out var v) ? v : 0;
    }

    /// <summary>Snapshot all counters as a sorted list. Pure read.</summary>
    public static IReadOnlyList<KeyValuePair<string, long>> Snapshot()
    {
        var list = new List<KeyValuePair<string, long>>(_counters.Count);
        foreach (var kv in _counters) list.Add(kv);
        list.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        return list;
    }

    /// <summary>Test-only reset. Kept here so xUnit fixtures don't
    /// touch private state.</summary>
    public static void ResetForTests()
    {
        _counters.Clear();
    }

    /// <summary>Plain-text Prometheus-style render of the snapshot.
    /// Format: <c>{name} {value}\n</c> per line, sorted by name.</summary>
    public static string FormatPrometheus()
    {
        var sb = new StringBuilder();
        foreach (var kv in Snapshot())
        {
            sb.Append(kv.Key);
            sb.Append(' ');
            sb.Append(kv.Value.ToString(CultureInfo.InvariantCulture));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static void Write(StringBuilder sb, string key, string value)
    {
        sb.Append('"').Append(key).Append("\":\"");
        // JsonEncodedText handles RFC 8259 escaping of the value content.
        sb.Append(JsonEncodedText.Encode(value ?? string.Empty));
        sb.Append('"');
    }

    private static void WriteNum(StringBuilder sb, string key, long value)
    {
        sb.Append('"').Append(key).Append("\":");
        sb.Append(value.ToString(CultureInfo.InvariantCulture));
    }
}
