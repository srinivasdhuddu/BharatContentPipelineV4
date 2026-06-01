// VL.cog.decision.engine — Innovation 4.9: render decision engine (the capstone).
//
// The cognitive layer now exposes three discovery primitives:
//   • 4.2 DNA cache         — one-job EXACT match (reuse the entire MP4)
//   • 4.7 StructuralNeighborhoodPlanner — one-job NEAR match (voice-only re-render)
//   • 4.8 CousinClusterCompactor        — population analytics (where am I burning money?)
//
// 4.9 is the CAPSTONE: a single pure planner that fuses 4.2 + 4.7 signals
// into ONE typed decision the orchestrator can act on. Instead of the
// caller priority-cascading through "first ask exact, then ask cousins,
// then fall back to fresh render," they make ONE call:
//
//     var d = RenderDecisionEngine.Decide(req, candidates, nowUtc);
//     switch (d.Decision) { ExactReuse → copy; VoiceOnly → re-tts; Fresh → render }
//
// Locked properties:
//
//   1. PURE — no I/O, no clock mutation, no DI. Same inputs → same output.
//   2. PRIORITY CASCADE is enforced internally:
//        ExactReuse > VoiceOnlyReRender > FreshRender
//      The engine NEVER recommends a lower tier when a higher tier is
//      available within policy.
//   3. CONFIDENCE is calibrated, not boolean:
//        ExactReuse        = 1.0 (deterministic — same MP4)
//        VoiceOnlyReRender = 0.5 + 0.4·recency + 0.1·density   ∈ [0.5, 1.0]
//        FreshRender       = 1.0 (we're certain we have to render)
//   4. RECENCY FACTOR — fresher cousins = higher trust their blob assets
//      still exist + are visually current. Tiers: <24h:1.0, <7d:0.7,
//      <30d:0.4, else 0.1.
//   5. DENSITY FACTOR — more cousins = stronger evidence the visual
//      recipe is genuinely reusable (not a fluke). min(N, 10) / 10.
//   6. POLICY GATE — when calibrated VoiceOnly confidence is below
//      MinConfidenceForVoiceOnly, the engine downgrades to FreshRender
//      with a reason string. Operator-tunable safety valve.
//   7. INTENT GATE + AGE filter inherited from 4.7 semantics.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The three render paths the engine can recommend.</summary>
public enum RenderDecision
{
    /// <summary>Identical DNA fingerprint exists — copy the cached MP4 (4.2).</summary>
    ExactReuse        = 0,
    /// <summary>Visual cousin exists — re-render voice + audio mix only (4.7).</summary>
    VoiceOnlyReRender = 1,
    /// <summary>No reusable prior render — full fresh render required.</summary>
    FreshRender       = 2,
}

/// <summary>Inbound query — describes the job being planned.</summary>
public sealed record RenderDecisionRequest(
    string TargetDnaFingerprint,
    string TargetStructuralFingerprint,
    UserRenderIntent TargetIntent,
    RenderMode TargetMode);

/// <summary>Tunable policy — sane defaults for production.</summary>
public sealed record RenderDecisionPolicy(
    /// <summary>Saving fraction for voice-only re-render (mirrors 4.7).</summary>
    double VoiceOnlyReRenderSavingsRatio = 0.65,
    /// <summary>Optional staleness window for cousins.</summary>
    TimeSpan? MaxNeighborAge = null,
    /// <summary>Defence-in-depth — structural FP already encodes intent.</summary>
    bool RequireExactIntentMatch = true,
    /// <summary>Below this calibrated confidence, downgrade VoiceOnly → FreshRender. 0 = never downgrade.</summary>
    double MinConfidenceForVoiceOnly = 0.0);

/// <summary>The single typed decision the orchestrator acts on.</summary>
public sealed record RenderDecisionResult(
    RenderDecision Decision,
    double Confidence,
    Guid? MatchedJobId,
    long EstimatedSavingsMs,
    string Reason);

/// <summary>Pure capstone planner — fuses 4.2 + 4.7 signals into one decision.</summary>
public static class RenderDecisionEngine
{
    /// <param name="request">Job-being-planned descriptor.</param>
    /// <param name="candidates">Population to search — typically the full <c>RenderOutputCache</c> snapshot.</param>
    /// <param name="nowUtc">Caller-supplied clock — keeps Decide pure.</param>
    /// <param name="policy">Optional — defaults to <c>new RenderDecisionPolicy()</c>.</param>
    public static RenderDecisionResult Decide(
        RenderDecisionRequest request,
        IEnumerable<StructuralNeighborCandidate> candidates,
        DateTimeOffset nowUtc,
        RenderDecisionPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(candidates);
        if (string.IsNullOrWhiteSpace(request.TargetDnaFingerprint))
            throw new ArgumentException("TargetDnaFingerprint required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.TargetStructuralFingerprint))
            throw new ArgumentException("TargetStructuralFingerprint required.", nameof(request));

        var p = policy ?? new RenderDecisionPolicy();
        if (p.VoiceOnlyReRenderSavingsRatio < 0 || p.VoiceOnlyReRenderSavingsRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "VoiceOnlyReRenderSavingsRatio must be in [0, 1].");
        if (p.MinConfidenceForVoiceOnly < 0 || p.MinConfidenceForVoiceOnly > 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MinConfidenceForVoiceOnly must be in [0, 1].");

        var pool = candidates.Where(c => c is not null).ToList();

        // ── Tier 1: ExactReuse (4.2 cache hit) ────────────────────────────
        var exact = pool.FirstOrDefault(c =>
            string.Equals(c.DnaFingerprint, request.TargetDnaFingerprint, StringComparison.Ordinal));
        if (exact is not null)
        {
            return new RenderDecisionResult(
                Decision:           RenderDecision.ExactReuse,
                Confidence:         1.0,
                MatchedJobId:       exact.JobId,
                EstimatedSavingsMs: exact.ActualWallTimeMs,   // we save the WHOLE thing
                Reason:             $"Exact DNA match found (JobId={exact.JobId}); copy cached MP4 for ~{exact.ActualWallTimeMs}ms savings.");
        }

        // ── Tier 2: VoiceOnlyReRender (4.7 structural cousin) ─────────────
        var cousins = pool
            .Where(c => string.Equals(c.StructuralFingerprint, request.TargetStructuralFingerprint, StringComparison.Ordinal))
            .Where(c => !string.Equals(c.DnaFingerprint, request.TargetDnaFingerprint, StringComparison.Ordinal))
            .Where(c => !p.RequireExactIntentMatch || c.Intent == request.TargetIntent)
            .Where(c => p.MaxNeighborAge is null
                        || nowUtc - c.CompletedAtUtc <= p.MaxNeighborAge.Value)
            .OrderByDescending(c => c.CompletedAtUtc)
            .ToList();

        if (cousins.Count > 0)
        {
            var closest    = cousins[0];
            var confidence = ComputeVoiceOnlyConfidence(closest, cousins.Count, nowUtc);
            var savings    = (long)(closest.ActualWallTimeMs * p.VoiceOnlyReRenderSavingsRatio);

            if (confidence < p.MinConfidenceForVoiceOnly)
            {
                return new RenderDecisionResult(
                    Decision:           RenderDecision.FreshRender,
                    Confidence:         1.0,
                    MatchedJobId:       null,
                    EstimatedSavingsMs: 0,
                    Reason:             $"Cousin found (JobId={closest.JobId}) but calibrated confidence {confidence:F2} below floor {p.MinConfidenceForVoiceOnly:F2} — downgraded to FreshRender.");
            }

            return new RenderDecisionResult(
                Decision:           RenderDecision.VoiceOnlyReRender,
                Confidence:         confidence,
                MatchedJobId:       closest.JobId,
                EstimatedSavingsMs: savings,
                Reason:             $"{cousins.Count} structural cousin(s); closest is JobId={closest.JobId} (completed {(int)(nowUtc - closest.CompletedAtUtc).TotalMinutes}m ago); voice-only re-render ~{savings}ms savings @ confidence {confidence:F2}.");
        }

        // ── Tier 3: FreshRender (no reuse possible) ───────────────────────
        return new RenderDecisionResult(
            Decision:           RenderDecision.FreshRender,
            Confidence:         1.0,
            MatchedJobId:       null,
            EstimatedSavingsMs: 0,
            Reason:             "No exact DNA match and no structural cousin in window — fresh render required.");
    }

    /// <summary>
    /// Calibrated confidence for a VoiceOnly recommendation:
    ///   0.5 base + 0.4·recency + 0.1·density, capped at 1.0.
    /// Recency: &lt;24h → 1.0, &lt;7d → 0.7, &lt;30d → 0.4, else 0.1.
    /// Density: min(neighborCount, 10) / 10.
    /// </summary>
    internal static double ComputeVoiceOnlyConfidence(
        StructuralNeighborCandidate closest,
        int neighborCount,
        DateTimeOffset nowUtc)
    {
        var age = nowUtc - closest.CompletedAtUtc;
        var recency =
            age < TimeSpan.FromHours(24) ? 1.0  :
            age < TimeSpan.FromDays(7)   ? 0.7  :
            age < TimeSpan.FromDays(30)  ? 0.4  :
                                           0.1;
        var density = Math.Min(neighborCount, 10) / 10.0;
        var conf = 0.5 + 0.4 * recency + 0.1 * density;
        return conf > 1.0 ? 1.0 : conf;
    }
}
