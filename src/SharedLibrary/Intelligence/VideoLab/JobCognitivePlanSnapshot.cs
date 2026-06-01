// VL.cog.feedback — Innovation 4.1: Replay Vault.
//
// Bridges JobCognitiveOrchestrator (plan-time, in-process projection) and
// RenderOutcomeJournal (outcome-time, learning loop input) by persisting a
// SLIM snapshot of every JobCognitivePlan keyed by JobId.
//
// Without this, Phase H's outcome capture only knows what
// RenderReadyEvent carries (JobId, total scenes, success flag), and falls
// back to placeholders for Intent / PredictedEtaMs / engine counts. With
// the vault, every captured JobOutcomeRecord is rich:
//
//   plan-time:    CognitivePlanController.Plan
//                   → JobCognitiveOrchestrator.Run
//                   → IJobCognitivePlanStore.SaveAsync(snapshot)
//
//   render-time:  RenderReadyEventHandler / RenderBatchFailedEventHandler
//                   → IJobCognitivePlanStore.GetAsync(jobId)
//                   → JobOutcomeRecord with REAL Intent + ETA + engines
//                   → IJobOutcomeStore.AppendAsync
//
// Locked properties (test-pinned):
//
//   1. SLIM — only the FACTS the journal needs. Full plan re-projection
//      from inputs is intentionally NOT supported (would couple us to an
//      ever-growing record graph).
//   2. UPSERT BY JOBID — re-plans for the same JobId overwrite. Matches
//      the orchestrator's idempotency and the JobOutcomeStore contract.
//   3. NO LIFECYCLE OWNERSHIP — the vault never deletes. Operators run
//      a separate retention job (out-of-scope here) when they need to.
//   4. PURE SHAPE — the From(...) extractor is deterministic and side-
//      effect free.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// The persisted slice of one <see cref="JobCognitivePlan"/>.
/// </summary>
public sealed record JobCognitivePlanSnapshot(
    Guid JobId,
    string ScriptHash,
    UserRenderIntent Intent,
    long PredictedEtaP50Ms,
    int TotalSceneCount,
    int BlenderSceneCount,
    int AsyncWorkerSceneCount,
    int FallbackSceneCount,
    int TotalAssetSlots,
    int ReuseCount,
    int RegenerateCount,
    IReadOnlyList<string> EnginesPlanned,
    DateTimeOffset PlannedAtUtc,
    string Fingerprint = "")
{
    /// <summary>
    /// Project a <see cref="JobCognitivePlan"/> down to its persistable
    /// snapshot. Pure; the caller supplies the wall-clock plan timestamp.
    /// When <paramref name="sceneIntents"/> is supplied, the Cinematic DNA
    /// Fingerprint (Innovation 4.2) is computed and stored alongside.
    /// </summary>
    public static JobCognitivePlanSnapshot From(
        JobCognitivePlan plan,
        string scriptHash,
        UserRenderIntent intent,
        DateTimeOffset plannedAtUtc,
        IReadOnlyList<SceneAssetIntent>? sceneIntents = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrWhiteSpace(scriptHash))
            throw new ArgumentException("scriptHash required.", nameof(scriptHash));

        var reuseCount = plan.Verdicts
            .Count(v => v.Decision is AssetReuseDecision.Reuse or AssetReuseDecision.SoftReuse);
        var regenerateCount = plan.Verdicts
            .Count(v => v.Decision == AssetReuseDecision.Regenerate);

        var enginesPlanned = plan.Routing.Batches
            .Where(b => !string.IsNullOrEmpty(b.EngineId))
            .Select(b => b.EngineId)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        var fingerprint = sceneIntents is not null
            ? CinematicDnaFingerprint.Compute(scriptHash, intent, plan, sceneIntents)
            : string.Empty;

        return new JobCognitivePlanSnapshot(
            JobId:                 plan.JobId,
            ScriptHash:            scriptHash,
            Intent:                intent,
            PredictedEtaP50Ms:     (long)plan.Eta.P50Ms,
            TotalSceneCount:       plan.Profile.TotalSceneCount,
            BlenderSceneCount:     plan.Profile.BlenderSceneCount,
            AsyncWorkerSceneCount: plan.Routing.AsyncWorkerSceneCount,
            FallbackSceneCount:    plan.Routing.FallbackSceneCount,
            TotalAssetSlots:       plan.AssetPlan.Requirements.Count,
            ReuseCount:            reuseCount,
            RegenerateCount:       regenerateCount,
            EnginesPlanned:        enginesPlanned,
            PlannedAtUtc:          plannedAtUtc,
            Fingerprint:           fingerprint);
    }
}

/// <summary>
/// The vault. Persistence-layer agnostic — see <c>EfJobCognitivePlanStore</c>
/// for production and <see cref="InMemoryJobCognitivePlanStore"/> for tests.
/// </summary>
public interface IJobCognitivePlanStore
{
    /// <summary>UPSERT-by-JobId. Re-plans overwrite the existing row.</summary>
    Task SaveAsync(JobCognitivePlanSnapshot snapshot, CancellationToken ct = default);

    /// <summary>Returns null when no snapshot exists for the given JobId.</summary>
    Task<JobCognitivePlanSnapshot?> GetAsync(Guid jobId, CancellationToken ct = default);
}

/// <summary>Process-local reference impl — used in tests + cold dev mode.</summary>
public sealed class InMemoryJobCognitivePlanStore : IJobCognitivePlanStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, JobCognitivePlanSnapshot> _byJobId = new();

    /// <inheritdoc />
    public Task SaveAsync(JobCognitivePlanSnapshot snapshot, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        lock (_gate) _byJobId[snapshot.JobId] = snapshot;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<JobCognitivePlanSnapshot?> GetAsync(Guid jobId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _byJobId.TryGetValue(jobId, out var snap);
            return Task.FromResult(snap);
        }
    }
}
