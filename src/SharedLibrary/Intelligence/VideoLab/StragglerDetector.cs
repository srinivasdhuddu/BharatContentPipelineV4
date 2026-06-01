// ============================================================================
// StragglerDetector — Innovation 5.9h
// ============================================================================
// THIRTIETH FUSION. The HEARTBEAT axis. Pure projection over a list of
// (nodeId, lastSeenUtc) heartbeats against an explicit nowUtc snapshot.
// Flags any node whose age (nowUtc - lastSeenUtc) exceeds the policy's
// StaleAfter threshold.
//
// Pure: no AMBIENT clock. nowUtc is an explicit parameter (per discipline
// §I-3 - math fully visible, no clock).
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NodeHeartbeat(string NodeId, DateTimeOffset LastSeenUtc);

public sealed record StragglerFinding(
    string NodeId,
    DateTimeOffset LastSeenUtc,
    TimeSpan Age,
    bool IsStraggler);

public sealed record StragglerPolicy(TimeSpan StaleAfter)
{
    public StragglerPolicy() : this(TimeSpan.FromMinutes(5)) { }

    public static StragglerPolicy Default { get; } = new();

    public TimeSpan StaleAfter { get; init; } = StaleAfter > TimeSpan.Zero
        ? StaleAfter
        : throw new ArgumentOutOfRangeException(nameof(StaleAfter));
}

public sealed record StragglerReport(
    IReadOnlyList<StragglerFinding> Findings,
    int StragglerCount,
    int HealthyCount,
    string Reason,
    StragglerPolicy AppliedPolicy);

public static class StragglerDetector
{
    private const string Ns = "VL.cog.heartbeat";

    public static StragglerReport Detect(
        IReadOnlyList<NodeHeartbeat> heartbeats,
        DateTimeOffset nowUtc,
        StragglerPolicy? policy = null)
    {
        if (heartbeats is null) throw new ArgumentNullException(nameof(heartbeats));
        policy ??= StragglerPolicy.Default;

        var findings = new List<StragglerFinding>(heartbeats.Count);
        int stragglers = 0, healthy = 0;

        foreach (var hb in heartbeats)
        {
            if (hb is null) throw new ArgumentNullException(nameof(heartbeats), "heartbeat cannot be null");
            var age = nowUtc - hb.LastSeenUtc;
            // Negative age (future heartbeat) is treated as healthy: age <= StaleAfter.
            bool stale = age > policy.StaleAfter;
            findings.Add(new StragglerFinding(
                NodeId:       hb.NodeId,
                LastSeenUtc:  hb.LastSeenUtc,
                Age:          age,
                IsStraggler:  stale));
            if (stale) stragglers++; else healthy++;
        }

        return new StragglerReport(
            Findings:       findings,
            StragglerCount: stragglers,
            HealthyCount:   healthy,
            Reason:         $"{Ns} stragglers={stragglers}/{findings.Count} stale-after={policy.StaleAfter}",
            AppliedPolicy:  policy);
    }
}
