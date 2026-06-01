// VL.cog.eta — ETA Engine.
//
// Closes architecture-review §"ETA Engine":
//
//     ETA = (missingAssets × avgTime) + queueWait + blenderTime
//
// Composes the cognitive surfaces this session built:
//   - JobAssetReadiness.RegenerateCount  → missingAssets (must-generate count)
//   - JobAssetReadiness.BlockedCount     → IsRenderable=false sentinel
//   - EditBlastRadius.EstimatedExtraRenderMs → incremental render cost
//
// The formula deliberately stays additive (not max() or critical-path), per
// review intent: the operator sees "5 s assets + 12 s queue + 8 s blender =
// 25 s total" and can tell at a glance which cost dominates. Pure: no I/O,
// no clock reads, no allocation per call beyond the returned record.
//
// Outputs a P50/P90 band so UI can render a range. P90 = P50 × (1 + σ) where
// σ accumulates from each contributing cost's variance (regen retries, queue
// jitter, blender-job tail latency). Confidence drops as the variance budget
// rises so the UI can grey-out the number when it's unreliable.
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Caller-supplied inputs to the ETA calculation. All times in ms.</summary>
public sealed record JobEtaInput(
    /// <summary>Asset readiness rollup. Drives the "missingAssets" term.</summary>
    JobAssetReadiness Readiness,
    /// <summary>Number of upstream jobs ahead of this one in the render queue.</summary>
    int QueueDepth = 0,
    /// <summary>Number of Blender (parametric or auto-directed) jobs this render dispatches.</summary>
    int BlenderJobCount = 0,
    /// <summary>Optional blast radius — when present, incremental render cost replaces full-render cost.</summary>
    EditBlastRadius? BlastRadius = null,
    /// <summary>Wall time per asset regeneration (ms). Default 30 s mirrors AssetFactoryService cold-start average.</summary>
    double MsPerAssetRegeneration = 30_000,
    /// <summary>Wall time per soft-reuse micro-adjustment (ms). Soft tier is much cheaper than full regen.</summary>
    double MsPerSoftReuseAdjust = 4_000,
    /// <summary>Average wait time per queued upstream job (ms).</summary>
    double MsPerQueueSlot = 6_000,
    /// <summary>Wall time per Blender job (ms). Default 90 s reflects parametric character render.</summary>
    double MsPerBlenderJob = 90_000,
    /// <summary>Full render cost when no blast radius is supplied (ms). Default 25 s for slideshow path.</summary>
    double MsForFullRender = 25_000);

/// <summary>The estimate, broken into named cost terms so the UI can show the dominant slice.</summary>
public sealed record JobEtaEstimate(
    /// <summary>Asset regeneration + soft-reuse adjustment cost.</summary>
    double AssetCostMs,
    /// <summary>Queue wait cost.</summary>
    double QueueCostMs,
    /// <summary>Blender job cost.</summary>
    double BlenderCostMs,
    /// <summary>Render cost — incremental (from BlastRadius) or full (MsForFullRender) or zero (BlastRadius.IsNoOp).</summary>
    double RenderCostMs,
    /// <summary>P50 = sum of cost terms.</summary>
    double P50Ms,
    /// <summary>P90 = P50 × (1 + σ) — pessimistic upper-bound for UI's high-water marker.</summary>
    double P90Ms,
    /// <summary>0..1 — drops when input has high variance (many retries, deep queue, blender involvement).</summary>
    double Confidence,
    /// <summary>False when readiness has any Blocked slot OR readiness rollup is empty (defensive).</summary>
    bool IsRenderable,
    /// <summary>Operator-facing one-liner — "5.0 s assets + 12.0 s queue + 8.0 s blender + 25.0 s render = 50.0 s (±20%)".</summary>
    string Breakdown)
{
    /// <summary>Sentinel constant returned when a job is non-renderable (Blocked slots).</summary>
    public const double NonRenderableSentinel = 0;
}

public static class EtaCalculator
{
    public static JobEtaEstimate Estimate(JobEtaInput input)
    {
        if (input is null) throw new System.ArgumentNullException(nameof(input));

        // Hard gate: a job with any Blocked slot, or with no slots at all,
        // cannot be rendered. ETA is meaningless — return the sentinel band
        // and let callers decide whether to display "—" or "BLOCKED".
        if (input.Readiness.BlockedCount > 0 || input.Readiness.TotalSlotCount == 0)
        {
            return new JobEtaEstimate(
                AssetCostMs:   0,
                QueueCostMs:   0,
                BlenderCostMs: 0,
                RenderCostMs:  0,
                P50Ms:         JobEtaEstimate.NonRenderableSentinel,
                P90Ms:         JobEtaEstimate.NonRenderableSentinel,
                Confidence:    0,
                IsRenderable:  false,
                Breakdown:     input.Readiness.BlockedCount > 0
                    ? $"BLOCKED: {input.Readiness.BlockedCount} slot(s) over retry budget"
                    : "BLOCKED: no asset slots planned");
        }

        // ── Cost terms ────────────────────────────────────────────────────
        // 1. Assets: each Regenerate slot costs MsPerAssetRegeneration; each
        //    SoftReuse costs MsPerSoftReuseAdjust (cheap, just operator review).
        var assetCost = (input.Readiness.RegenerateCount * input.MsPerAssetRegeneration)
                      + (input.Readiness.SoftReuseCount  * input.MsPerSoftReuseAdjust);

        // 2. Queue: simple multiplicative depth × per-slot wait.
        var queueCost = input.QueueDepth * input.MsPerQueueSlot;

        // 3. Blender: per-job time.
        var blenderCost = input.BlenderJobCount * input.MsPerBlenderJob;

        // 4. Render: incremental when blast radius supplied, else full.
        //    A noop blast radius (zero dirty) explicitly costs zero — the
        //    Orchestrator can short-circuit without dispatching a render.
        double renderCost;
        if (input.BlastRadius is null)
        {
            renderCost = input.MsForFullRender;
        }
        else if (input.BlastRadius.IsNoOp)
        {
            renderCost = 0;
        }
        else
        {
            renderCost = input.BlastRadius.EstimatedExtraRenderMs;
        }

        var p50 = assetCost + queueCost + blenderCost + renderCost;

        // ── Variance budget σ ─────────────────────────────────────────────
        // Each contributing cost adds a fraction to σ proportional to its
        // share of P50. Heuristic but stable: regen has highest variance
        // (model retries, prompt drift), blender second (GPU contention),
        // queue third (upstream jitter), render lowest (deterministic ffmpeg).
        double sigma = 0;
        if (p50 > 0)
        {
            sigma += 0.40 * (assetCost   / p50);   // regen retries can balloon
            sigma += 0.25 * (blenderCost / p50);   // GPU contention tail
            sigma += 0.15 * (queueCost   / p50);   // upstream jitter
            sigma += 0.05 * (renderCost  / p50);   // ffmpeg is the predictable one
        }
        var p90 = p50 * (1.0 + sigma);

        // Confidence: 1 - sigma, floored at 0. UI uses this to grey-out the
        // number when σ > 1.0 (band wider than the median itself).
        var confidence = System.Math.Max(0.0, 1.0 - sigma);

        var breakdown = FormatBreakdown(assetCost, queueCost, blenderCost, renderCost, p50, sigma);

        return new JobEtaEstimate(
            AssetCostMs:   assetCost,
            QueueCostMs:   queueCost,
            BlenderCostMs: blenderCost,
            RenderCostMs:  renderCost,
            P50Ms:         p50,
            P90Ms:         p90,
            Confidence:    confidence,
            IsRenderable:  true,
            Breakdown:     breakdown);
    }

    private static string FormatBreakdown(double assets, double queue, double blender, double render, double p50, double sigma)
    {
        // F1 seconds for human readability. ±N% for the band.
        string Sec(double ms) => (ms / 1000.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        var bandPct = (sigma * 100.0).ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
        return $"{Sec(assets)} s assets + {Sec(queue)} s queue + {Sec(blender)} s blender + {Sec(render)} s render = {Sec(p50)} s (±{bandPct}%)";
    }
}
