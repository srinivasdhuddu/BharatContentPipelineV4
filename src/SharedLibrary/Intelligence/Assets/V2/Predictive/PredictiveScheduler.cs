// AL8 — Asset Library v2 · PredictiveScheduler.
//
// Pure-static · stateless · reason-traced.  Reads an upcoming job
// plan, runs each spec through AssetSearcher, and routes:
//   • Hit / DegradedHit          → AlreadyCovered (no enqueue)
//   • HardBlocked                → Blocked       (no silent override)
//   • GenerationRequired         → Enqueue       (push to predictive queue)
//
// Determinism (charter rule #4): output order is the input plan order,
// secondary order by RequiredAssets index.  No clock, no PRNG.
//
// Reason-trace asset.predict.scheduler echoed in every Reason.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Predictive;

public static class PredictiveScheduler
{
    public const string Ns = "asset.predict.scheduler";

    /// <summary>
    /// Plan demand for an upcoming job batch.  Returns one
    /// <see cref="PredictiveDemand"/> per (job, spec) pair, in input
    /// order.  Idempotent — same (source, plan) pair always produces
    /// the same demand list.
    /// </summary>
    public static ImmutableArray<PredictiveDemand> PlanDemand(
        IAssetCandidateSource source,
        ImmutableArray<PlannedJob> plan)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (plan.IsDefault) throw new ArgumentNullException(nameof(plan));

        var b = ImmutableArray.CreateBuilder<PredictiveDemand>();
        foreach (var job in plan)
        {
            if (job is null)
                throw new ArgumentException($"{Ns}: plan contains a null PlannedJob.", nameof(plan));
            if (job.RequiredAssets.IsDefaultOrEmpty) continue;

            foreach (var spec in job.RequiredAssets)
            {
                var verdict = AssetSearcher.Search(source, spec);
                b.Add(verdict switch
                {
                    AssetSearchVerdict.Hit hit
                        => new PredictiveDemand.AlreadyCovered(spec,
                            $"{Ns}: job={job.JobId} story={job.StoryId} → Hit (score={hit.Score})"),
                    AssetSearchVerdict.DegradedHit deg
                        => new PredictiveDemand.AlreadyCovered(spec,
                            $"{Ns}: job={job.JobId} story={job.StoryId} → DegradedHit (score={deg.Score}, ascend={deg.AscendDistance})"),
                    AssetSearchVerdict.HardBlocked hb
                        => new PredictiveDemand.Blocked(spec,
                            $"{Ns}: job={job.JobId} story={job.StoryId} → HardBlocked ({hb.BlockedAssetIds.Count} candidates blocked) — never enqueued"),
                    AssetSearchVerdict.GenerationRequired gr
                        => new PredictiveDemand.Enqueue(gr.Spec,
                            $"{Ns}: job={job.JobId} story={job.StoryId} → GenerationRequired (kind={gr.Spec.Kind}, bcp47={gr.Spec.Bcp47}) — enqueueing"),
                    _ => new PredictiveDemand.Blocked(spec,
                            $"{Ns}: job={job.JobId} unknown verdict {verdict.GetType().Name}"),
                });
            }
        }

        return b.ToImmutable();
    }

    /// <summary>
    /// Push every <see cref="PredictiveDemand.Enqueue"/> from
    /// <paramref name="demands"/> into <paramref name="queue"/>.  Returns
    /// the count of NEW enqueues (re-enqueues of an already-pending spec
    /// are deduped by the queue and counted as 0).
    /// </summary>
    public static int Push(
        IAssetPredictiveQueue queue,
        ImmutableArray<PredictiveDemand> demands)
    {
        if (queue is null) throw new ArgumentNullException(nameof(queue));
        if (demands.IsDefault) throw new ArgumentNullException(nameof(demands));

        int added = 0;
        foreach (var d in demands)
            if (d is PredictiveDemand.Enqueue e && queue.Enqueue(e.Spec))
                added++;
        return added;
    }
}
