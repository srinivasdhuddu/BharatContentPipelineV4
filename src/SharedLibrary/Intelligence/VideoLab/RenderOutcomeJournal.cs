// VL.cog.feedback — Render Outcome Journal (Phase E).
//
// The cognitive plane's LEARNING LOOP. Closes the architecture review's
// final innovation:
//
//   "Phase E — Feedback Intelligence Loop. Past job outcomes should bias
//    future decisions: which intent maps to which modes, which engines
//    are healthy, how much ETA drifts in practice, what reuse rate to
//    expect for a given intent."
//
// Position in the cognitive plane:
//
//   Past JobOutcomeRecord[]
//          ↓
//   RenderOutcomeJournal.Project   ← THIS FILE
//          ↓
//   RenderOutcomePriors
//          ↓
//   Bias future calls to:
//     • JobCognitiveOrchestrator (intent → mode mapping for Auto)
//     • EtaCalculator            (multiply P50 by intent's drift factor)
//     • RenderEngineRouter       (mark engines unhealthy when failure > 0.20)
//     • AssetReuseEngine         (relax/tighten thresholds per intent)
//
// Locked properties (test-pinned):
//
//   1. PURE — no I/O, no clock; caller passes asOfUtc.
//   2. DETERMINISTIC — same records + same asOf → byte-stable priors.
//   3. LOOKBACK FILTER — optional. When set, records older than
//      (asOfUtc - lookback) are ignored. Drives the "recent regime"
//      property: a 30-day rolling window beats a stale 6-month average.
//   4. EMPTY JOURNAL → empty priors with neutral defaults
//      (SuccessRate=1, DriftFactor=1, FailureRate=0). Callers should
//      check TotalSampleCount before trusting numbers.
//   5. ETA DRIFT CLAMP — actual/predicted is clamped to [0.5, 3.0]
//      per record to prevent one outlier (e.g. a stuck job that took
//      48 hours) from poisoning the average.
//   6. CONFIDENCE SCALING — confidence is min(SampleCount/30, 1.0):
//      30 samples = full confidence, fewer = proportionally less.
//   7. ENGINE HEALTH RULE — IsRecommendedHealthy iff FailureRate < 0.20
//      AND RunCount >= 5 (don't condemn an engine on 1 bad day).
//   8. SORT ORDER — ByIntent ascending enum, ByEngine ascending Ordinal.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// One historical job outcome. Caller persists these (DB / event store);
/// the journal is a pure projection that never touches storage.
/// </summary>
public sealed record JobOutcomeRecord(
    Guid JobId,
    UserRenderIntent Intent,
    JobLifecycleStage FinalStage,
    bool Succeeded,
    long PredictedEtaMs,
    long ActualWallTimeMs,
    int TotalSceneCount,
    int BlenderSceneCount,
    int FallbackSceneCount,
    int ReuseCount,
    int RegenerateCount,
    int TotalAssetSlots,
    IReadOnlyList<string> EnginesUsed,
    IReadOnlyList<string> EnginesFailed,
    DateTimeOffset CompletedAtUtc,
    RenderFailureReason FailureReason = RenderFailureReason.Unknown);

/// <summary>Per-intent learned priors. Fed back into future planning.</summary>
public sealed record IntentPrior(
    UserRenderIntent Intent,
    int SampleCount,
    double SuccessRate,
    double EtaDriftFactor,
    double ReuseHitRate,
    double FallbackRate,
    double Confidence);

/// <summary>Per-engine learned priors. Fed back into router health checks.</summary>
public sealed record EnginePrior(
    string EngineId,
    int RunCount,
    int FailureCount,
    double FailureRate,
    bool IsRecommendedHealthy);

/// <summary>Job-level rollup of all priors as of a moment in time.</summary>
public sealed record RenderOutcomePriors(
    int TotalSampleCount,
    IReadOnlyList<IntentPrior> ByIntent,
    IReadOnlyList<EnginePrior> ByEngine,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<EngineFailurePattern>? FailurePatterns = null);

public static class RenderOutcomeJournal
{
    /// <summary>Default ETA drift floor — one outlier can't pull below 0.5×.</summary>
    public const double EtaDriftFloor = 0.5;
    /// <summary>Default ETA drift ceiling — one outlier can't push above 3×.</summary>
    public const double EtaDriftCeiling = 3.0;
    /// <summary>30 samples for full confidence — below this, scale linearly.</summary>
    public const int ConfidenceFullSampleCount = 30;
    /// <summary>Engine health threshold — failure rate ≥ this ⇒ unhealthy.</summary>
    public const double EngineUnhealthyFailureRate = 0.20;
    /// <summary>Engine sample floor — ignore failure rate until this many runs.</summary>
    public const int EngineMinRunsForHealthVerdict = 5;

    /// <summary>
    /// Project a list of historical job outcomes into actionable priors as of
    /// <paramref name="asOfUtc"/>. Pure, deterministic.
    /// </summary>
    /// <param name="records">Immutable history. Order doesn't matter.</param>
    /// <param name="asOfUtc">Caller-supplied "now". Lookback is computed from this.</param>
    /// <param name="lookback">
    /// When set, records older than (asOfUtc - lookback) are ignored.
    /// When null, the entire history is considered.
    /// </param>
    public static RenderOutcomePriors Project(
        IReadOnlyList<JobOutcomeRecord> records,
        DateTimeOffset asOfUtc,
        TimeSpan? lookback = null)
    {
        ArgumentNullException.ThrowIfNull(records);

        // 1. Apply optional lookback filter
        var cutoff = lookback.HasValue ? asOfUtc - lookback.Value : DateTimeOffset.MinValue;
        var filtered = records.Where(r => r.CompletedAtUtc >= cutoff).ToArray();

        // 2. Group by intent, project per-intent priors
        var byIntent = filtered
            .GroupBy(r => r.Intent)
            .Select(g => ProjectIntentPrior(g.Key, g.ToArray()))
            .OrderBy(p => (int)p.Intent)
            .ToArray();

        // 3. Engine usage / failure tally
        var engineRuns    = new Dictionary<string, int>(StringComparer.Ordinal);
        var engineFailures = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var r in filtered)
        {
            foreach (var e in r.EnginesUsed   ?? Array.Empty<string>())
                engineRuns[e]    = engineRuns.GetValueOrDefault(e)     + 1;
            foreach (var e in r.EnginesFailed ?? Array.Empty<string>())
                engineFailures[e] = engineFailures.GetValueOrDefault(e) + 1;
        }

        var byEngine = engineRuns.Keys
            .Select(id =>
            {
                var runs = engineRuns[id];
                var fails = engineFailures.GetValueOrDefault(id);
                var rate = runs == 0 ? 0.0 : (double)fails / runs;
                var healthy = runs < EngineMinRunsForHealthVerdict || rate < EngineUnhealthyFailureRate;
                return new EnginePrior(id, runs, fails, rate, healthy);
            })
            .OrderBy(e => e.EngineId, StringComparer.Ordinal)
            .ToArray();

        // Innovation 4.4 — Failure Memory: per-engine breakdown by reason.
        // Every failed record attributes its FailureReason to every engine
        // listed in EnginesFailed (the handler emits the planned engine
        // roster on a batch-level failure; future per-scene attribution
        // can sharpen this without changing the projection shape).
        var failureCounts = new Dictionary<string, Dictionary<RenderFailureReason, int>>(StringComparer.Ordinal);
        foreach (var r in filtered)
        {
            if (r.Succeeded) continue;
            foreach (var engineId in r.EnginesFailed ?? Array.Empty<string>())
            {
                if (!failureCounts.TryGetValue(engineId, out var bucket))
                {
                    bucket = new Dictionary<RenderFailureReason, int>();
                    failureCounts[engineId] = bucket;
                }
                bucket[r.FailureReason] = bucket.GetValueOrDefault(r.FailureReason) + 1;
            }
        }

        var failurePatterns = failureCounts
            .Select(kvp =>
            {
                var total    = kvp.Value.Values.Sum();
                var dominant = kvp.Value
                    .OrderByDescending(p => p.Value)
                    .ThenBy(p => (int)p.Key)
                    .First().Key;
                return new EngineFailurePattern(
                    EngineId:          kvp.Key,
                    TotalFailureCount: total,
                    DominantReason:    dominant,
                    CountsByReason:    kvp.Value);
            })
            .OrderBy(p => p.EngineId, StringComparer.Ordinal)
            .ToArray();

        return new RenderOutcomePriors(
            TotalSampleCount: filtered.Length,
            ByIntent:         byIntent,
            ByEngine:         byEngine,
            GeneratedAtUtc:   asOfUtc,
            FailurePatterns:  failurePatterns);
    }

    /// <summary>
    /// Find the prior for one intent. Returns the neutral-default prior
    /// (success=1, drift=1, confidence=0) if the intent has no samples.
    /// </summary>
    public static IntentPrior For(this RenderOutcomePriors priors, UserRenderIntent intent)
    {
        ArgumentNullException.ThrowIfNull(priors);
        return priors.ByIntent.FirstOrDefault(p => p.Intent == intent)
               ?? NeutralPrior(intent);
    }

    /// <summary>Neutral default — used when no samples exist for an intent.</summary>
    public static IntentPrior NeutralPrior(UserRenderIntent intent) =>
        new(intent,
            SampleCount:     0,
            SuccessRate:     1.0,
            EtaDriftFactor:  1.0,
            ReuseHitRate:    0.0,
            FallbackRate:    0.0,
            Confidence:      0.0);

    /// <summary>
    /// Composition helper: bias a fresh ETA estimate by an intent prior's
    /// drift factor, blended with the prior's confidence. Pure.
    /// </summary>
    /// <remarks>
    /// blended = (1 - confidence) × 1.0 + confidence × DriftFactor
    /// At confidence=0, the original estimate is unchanged (no learning yet).
    /// At confidence=1, the estimate is multiplied by DriftFactor (fully learned).
    /// </remarks>
    public static JobEtaEstimate BiasEta(this IntentPrior prior, JobEtaEstimate estimate)
    {
        ArgumentNullException.ThrowIfNull(prior);
        ArgumentNullException.ThrowIfNull(estimate);
        if (!estimate.IsRenderable) return estimate;

        var blendedDrift = (1.0 - prior.Confidence) * 1.0 + prior.Confidence * prior.EtaDriftFactor;
        return estimate with
        {
            P50Ms = estimate.P50Ms * blendedDrift,
            P90Ms = estimate.P90Ms * blendedDrift,
        };
    }

    // ─── Internals ──────────────────────────────────────────────────────

    private static IntentPrior ProjectIntentPrior(UserRenderIntent intent, IReadOnlyList<JobOutcomeRecord> samples)
    {
        var n = samples.Count;
        if (n == 0) return NeutralPrior(intent);

        var successCount = samples.Count(r => r.Succeeded);
        var successRate  = (double)successCount / n;

        // Drift only counts successful jobs with a positive predicted ETA.
        var driftSamples = samples
            .Where(r => r.Succeeded && r.PredictedEtaMs > 0)
            .Select(r => Math.Clamp(
                (double)r.ActualWallTimeMs / r.PredictedEtaMs,
                EtaDriftFloor, EtaDriftCeiling))
            .ToArray();
        var driftFactor = driftSamples.Length == 0 ? 1.0 : driftSamples.Average();

        var totalSlots = samples.Sum(r => (long)r.TotalAssetSlots);
        var totalReuse = samples.Sum(r => (long)r.ReuseCount);
        var reuseRate  = totalSlots == 0 ? 0.0 : (double)totalReuse / totalSlots;

        var totalScenes   = samples.Sum(r => (long)r.TotalSceneCount);
        var totalFallback = samples.Sum(r => (long)r.FallbackSceneCount);
        var fallbackRate  = totalScenes == 0 ? 0.0 : (double)totalFallback / totalScenes;

        var confidence = Math.Min(1.0, (double)n / ConfidenceFullSampleCount);

        return new IntentPrior(
            Intent:         intent,
            SampleCount:    n,
            SuccessRate:    successRate,
            EtaDriftFactor: driftFactor,
            ReuseHitRate:   reuseRate,
            FallbackRate:   fallbackRate,
            Confidence:     confidence);
    }
}
