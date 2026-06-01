using System;
using System.Collections.Generic;
using SharedLibrary.Contracts;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 1.8 — Reason aggregator. Collects every
/// VL.cog.* trace emitted by stages of a job and exposes them in a
/// canonical order so recipe.json.reasons[] is deterministic.
/// </summary>
public sealed class ReasonAggregator
{
    private readonly List<ReasonTrace> _traces = new();
    private readonly object _lock = new();

    public void Add(string jobId, string stageId, string ns, string reason)
    {
        lock (_lock)
        {
            _traces.Add(new ReasonTrace(jobId, stageId, ns, reason, DateTime.UtcNow));
        }
    }

    public void AddAll(string jobId, string stageId, IEnumerable<string> reasons)
    {
        if (reasons is null) return;
        foreach (var r in reasons)
        {
            // Extract namespace prefix VL.cog.<axis>
            int sp = r.IndexOf(' ');
            string ns = sp > 0 && r.StartsWith("VL.cog.", StringComparison.Ordinal) ? r[..sp] : "VL.cog.unknown";
            Add(jobId, stageId, ns, r);
        }
    }

    public IReadOnlyList<ReasonTrace> Snapshot()
    {
        lock (_lock)
        {
            // Stable order: stageId then insertion order.
            var arr = _traces.ToArray();
            Array.Sort(arr, (a, b) =>
            {
                int c = string.CompareOrdinal(a.StageId, b.StageId);
                if (c != 0) return c;
                return 0; // preserve insertion order within stage
            });
            return arr;
        }
    }
}
