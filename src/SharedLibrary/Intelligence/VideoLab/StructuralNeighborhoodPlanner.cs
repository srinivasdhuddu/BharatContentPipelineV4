// VL.cog.structural.neighborhood — Innovation 4.7: structural fingerprint neighbor finder.
//
// Where the cinematic DNA fingerprint enables EXACT-match cache hits
// (copy the entire MP4), the structural fingerprint enables NEAR-MATCH
// reuse: same visual recipe, different script. Two cousin jobs share
// every pixel of the rendered frames — only the voice-over and audio
// mix need to be re-rendered.
//
// This planner is PURE READ-ONLY DISCOVERY. It does not execute any
// reuse — it just tells the caller "you have N visual cousins, the
// closest one finished {ago}, and a voice-only re-render would save
// approximately {X} ms compared to a fresh full render."
//
// Locked properties:
//
//   1. PURE — Plan() takes data in, returns data out. No I/O, no clock
//      mutation (the caller passes in 'nowUtc'). Deterministic for a
//      given (target, candidates, policy) triple.
//   2. SELF-EXCLUSION — the target's own fingerprint may appear in the
//      candidate list (callers often pass the whole RenderOutputCache);
//      when it does, it is filtered out by JobId match if provided.
//   3. STRUCTURAL-ONLY — the planner does not look at the full DNA
//      fingerprint. Two jobs with the same structural FP but DIFFERENT
//      DNA (= same visuals, different script) are exactly the target.
//   4. STALENESS RESPECTED — `MaxNeighborAge` filters out cousins
//      whose render is older than the threshold (defaults to "no limit").
//   5. INTENT GATE — the structural fingerprint already encodes intent,
//      but defence-in-depth: `RequireExactIntentMatch` (default true)
//      filters again.
//   6. SAVINGS = ratio × wall-clock — a config-tunable
//      VoiceOnlyReRenderSavingsRatio (default 0.65) maps the closest
//      neighbor's actualWallTimeMs into estimated savings.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One candidate row the planner can match against.</summary>
public sealed record StructuralNeighborCandidate(
    Guid JobId,
    string StructuralFingerprint,
    string DnaFingerprint,
    string ScriptHash,
    UserRenderIntent Intent,
    RenderMode DominantMode,
    long ActualWallTimeMs,
    DateTimeOffset CompletedAtUtc);

/// <summary>Tunable policy. Sane defaults for production.</summary>
public sealed record StructuralNeighborhoodPolicy(
    /// <summary>Estimated portion of wall-clock saved by skipping rendering and only re-doing voice/audio. 0.65 = "voice-only re-render takes 35% of full render time".</summary>
    double VoiceOnlyReRenderSavingsRatio = 0.65,
    /// <summary>Optional max age — null = no limit.</summary>
    TimeSpan? MaxNeighborAge = null,
    /// <summary>Defence-in-depth — structural FP already encodes intent.</summary>
    bool RequireExactIntentMatch = true,
    /// <summary>Hard cap on candidates returned in <see cref="StructuralNeighborhoodResult.AllNeighbors"/>.</summary>
    int MaxNeighborsReturned = 25);

/// <summary>Output of one neighborhood lookup.</summary>
public sealed record StructuralNeighborhoodResult(
    string TargetStructuralFingerprint,
    int NeighborCount,
    StructuralNeighborCandidate? ClosestNeighbor,
    long EstimatedVoiceOnlyReRenderSavingsMs,
    IReadOnlyList<StructuralNeighborCandidate> AllNeighbors,
    string Reason)
{
    public static StructuralNeighborhoodResult Empty(string structural, string reason) => new(
        TargetStructuralFingerprint:        structural,
        NeighborCount:                      0,
        ClosestNeighbor:                    null,
        EstimatedVoiceOnlyReRenderSavingsMs:0,
        AllNeighbors:                       Array.Empty<StructuralNeighborCandidate>(),
        Reason:                             reason);
}

/// <summary>Pure planner. Given a target and a candidate set, find visual cousins.</summary>
public static class StructuralNeighborhoodPlanner
{
    /// <param name="targetStructuralFingerprint">The job-being-planned's structural FP.</param>
    /// <param name="targetIntent">The job-being-planned's intent (for gate).</param>
    /// <param name="targetDnaFingerprint">The job-being-planned's full DNA FP. Candidates with the SAME DNA FP are exact-match cache hits, not structural neighbors — they are excluded.</param>
    /// <param name="candidates">Universe to search. Typically every row of <c>RenderOutputCache</c>.</param>
    /// <param name="nowUtc">Caller-provided clock — keeps Plan pure.</param>
    /// <param name="policy">Optional policy — defaults to <c>new StructuralNeighborhoodPolicy()</c>.</param>
    public static StructuralNeighborhoodResult Plan(
        string targetStructuralFingerprint,
        UserRenderIntent targetIntent,
        string targetDnaFingerprint,
        IEnumerable<StructuralNeighborCandidate> candidates,
        DateTimeOffset nowUtc,
        StructuralNeighborhoodPolicy? policy = null)
    {
        if (string.IsNullOrWhiteSpace(targetStructuralFingerprint))
            throw new ArgumentException("targetStructuralFingerprint required.", nameof(targetStructuralFingerprint));
        ArgumentNullException.ThrowIfNull(candidates);
        var p = policy ?? new StructuralNeighborhoodPolicy();
        if (p.VoiceOnlyReRenderSavingsRatio < 0 || p.VoiceOnlyReRenderSavingsRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "VoiceOnlyReRenderSavingsRatio must be in [0, 1].");
        if (p.MaxNeighborsReturned < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MaxNeighborsReturned must be ≥ 1.");

        var matches = candidates
            .Where(c => c is not null)
            .Where(c => string.Equals(c.StructuralFingerprint, targetStructuralFingerprint, StringComparison.Ordinal))
            // Exact DNA match means it's an INTENT 4.2 cache hit, not a 4.7 cousin.
            .Where(c => !string.Equals(c.DnaFingerprint, targetDnaFingerprint, StringComparison.Ordinal))
            .Where(c => !p.RequireExactIntentMatch || c.Intent == targetIntent)
            .Where(c => p.MaxNeighborAge is null
                        || nowUtc - c.CompletedAtUtc <= p.MaxNeighborAge.Value)
            .OrderByDescending(c => c.CompletedAtUtc)
            .ToList();

        if (matches.Count == 0)
            return StructuralNeighborhoodResult.Empty(
                targetStructuralFingerprint,
                "No structural neighbors — this visual recipe has no prior renders to reuse.");

        var closest = matches[0];
        var savings = (long)(closest.ActualWallTimeMs * p.VoiceOnlyReRenderSavingsRatio);

        var capped = matches.Count <= p.MaxNeighborsReturned
            ? (IReadOnlyList<StructuralNeighborCandidate>)matches
            : matches.Take(p.MaxNeighborsReturned).ToList();

        return new StructuralNeighborhoodResult(
            TargetStructuralFingerprint:        targetStructuralFingerprint,
            NeighborCount:                      matches.Count,
            ClosestNeighbor:                    closest,
            EstimatedVoiceOnlyReRenderSavingsMs:savings,
            AllNeighbors:                       capped,
            Reason:                             $"{matches.Count} structural neighbor(s) — closest is JobId={closest.JobId} (script={closest.ScriptHash}, completed {(int)(nowUtc - closest.CompletedAtUtc).TotalMinutes}m ago, est voice-only re-render savings={savings}ms).");
    }
}
