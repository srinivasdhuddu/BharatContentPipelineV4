// P2.11 — Signed pin of the all-13 first-output orchestration:
// generalizes P2.10 `T01FirstOutputMatrix` to every canonical story
// (T01..T13). Fuses P2.7 + P2.8 + P2.9 per-story into one deterministic
// plan + signed acceptance manifest.
//
// Pure-static, sealed, deterministic. Reason-trace Ns:
// cinema.phase2.story-first-output (per-story) +
// cinema.phase2.all-stories-first-output (aggregate).
//
// AUDIT (Rule 13):
//   • P2.3 `StoryboardShotMatrix.CanonicalStoryIds` pins 13 IDs (Ordinal).
//   • P2.7 `BlenderShotDispatchMatrix.PlanAll(storyId)` works for all 13.
//   • P2.8 `StoryOutputBundleMatrix.Plan(storyId)` works for all 13.
//   • P2.9 `LegalPublishGateMatrix.Plan(storyId)` PASSES 13/13 today.
//   • P2.10 `T01FirstOutputMatrix.Plan()` is the T01 anchor.
//     We generalize the same orchestration shape — same step kinds,
//     same content-hash recipes (delegated to T01FirstOutputMatrix
//     helpers) — so the T01 row of P2.11 produces identical hashes
//     + execution order to P2.10. Charter-pinned equivalence.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the deterministic ORCHESTRATION CONTRACT for
//   each of the 13 stories. The actual pixel render is Live and not
//   exercised here. Final-output bytes-hashes remain NOT charter-pinned
//   (mirrors P2.10 + P2.7 #1 deferral).

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.LegalGate;
using SharedLibrary.RenderDispatch;
using SharedLibrary.Storyboard;
using SharedLibrary.StoryBundle;

namespace SharedLibrary.FirstOutput;

/// <summary>P2.11 — one resolved per-story first-output orchestration step.</summary>
public sealed record StoryOrchestrationStep(
    int    Ordinal,
    string Kind,           // "gate" | "shot" | "mux"
    string Key,
    string ContractHashHex,
    string Reason);

/// <summary>P2.11 — one resolved per-story first-output plan.</summary>
public sealed record StoryFirstOutputPlan(
    string                                  StoryId,
    string                                  Tier,
    string                                  GatePrecheckHashHex,
    bool                                    GatePublishAllowed,
    ImmutableArray<BlenderShotDispatchPlan> PerShotDispatchPlans,
    string                                  PerShotDispatchHashHex,
    string                                  BundlePlanHashHex,
    string                                  ExpectedFinalOutputRelPath,
    string                                  ExpectedConcatListRelPath,
    int                                     ExpectedTotalFrames,
    double                                  ExpectedTotalDurationSec,
    int                                     OrchestrationStepCount,
    string                                  ExecutionOrderCanonical,
    string                                  OrchestrationHashHex,
    ImmutableArray<StoryOrchestrationStep>  Steps,
    string                                  Reason);

/// <summary>
/// P2.11 — Pure-static pin of the per-story first-output orchestration
/// contract. Generalizes the P2.10 T01 anchor to any canonical storyId.
/// Hash recipes delegate to <see cref="T01FirstOutputMatrix"/> helpers
/// so the T01 row is byte-identical to the P2.10 anchor (charter-pinned).
/// </summary>
public static class StoryFirstOutputMatrix
{
    public const string Ns = "cinema.phase2.story-first-output";

    public const string StepKindGate = T01FirstOutputMatrix.StepKindGate;
    public const string StepKindShot = T01FirstOutputMatrix.StepKindShot;
    public const string StepKindMux  = T01FirstOutputMatrix.StepKindMux;

    /// <summary>Build the per-story first-output orchestration plan.</summary>
    public static StoryFirstOutputPlan Plan(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);

        var gate   = LegalPublishGateMatrix.Plan(storyId);
        var bundle = StoryOutputBundleMatrix.Plan(storyId);
        var shots  = BlenderShotDispatchMatrix.PlanAll(storyId);

        string gateHash   = T01FirstOutputMatrix.HashHex16(
            T01FirstOutputMatrix.GatePrecheckContent(gate));
        string shotsHash  = T01FirstOutputMatrix.HashHex16(
            T01FirstOutputMatrix.PerShotDispatchContent(shots));
        string bundleHash = T01FirstOutputMatrix.HashHex16(
            LegalPublishGateMatrix.BundleContractContent(bundle));

        var stepBuilder = ImmutableArray.CreateBuilder<StoryOrchestrationStep>(
            shots.Length + 2);

        stepBuilder.Add(new StoryOrchestrationStep(
            Ordinal:         1,
            Kind:            StepKindGate,
            Key:             storyId,
            ContractHashHex: gateHash,
            Reason:          Ns + "|step=gate|story=" + storyId
                              + "|decision=" + gate.GateDecision
                              + "|allowed=" + (gate.PublishAllowed ? "true" : "false")));

        for (int i = 0; i < shots.Length; i++)
        {
            var s = shots[i];
            string shotHash = T01FirstOutputMatrix.HashHex16(
                T01FirstOutputMatrix.PerShotContent(s));
            stepBuilder.Add(new StoryOrchestrationStep(
                Ordinal:         2 + i,
                Kind:            StepKindShot,
                Key:             s.ShotKey,
                ContractHashHex: shotHash,
                Reason:          Ns + "|step=shot|shot=" + s.ShotKey
                                  + "|frames=" + s.FrameCount.ToString(CultureInfo.InvariantCulture)
                                  + "|out=" + s.OutputRelPath));
        }

        stepBuilder.Add(new StoryOrchestrationStep(
            Ordinal:         2 + shots.Length,
            Kind:            StepKindMux,
            Key:             storyId + "-mux",
            ContractHashHex: bundleHash,
            Reason:          Ns + "|step=mux|story=" + storyId
                              + "|final=" + bundle.FinalOutputRelPath
                              + "|frames=" + bundle.TotalFrames.ToString(CultureInfo.InvariantCulture)));

        var steps = stepBuilder.ToImmutable();

        string execOrder = string.Join("|", steps.Select(x => x.Kind + ":" + x.Key));

        // Per-story orchestration hash = 16-hex of canonical roll-up of
        // (gate, shots, bundle, execOrder).
        string rollup = string.Format(CultureInfo.InvariantCulture,
            "{0}|story={1}|tier={2}|gate={3}|shots={4}|bundle={5}|exec={6}",
            Ns, storyId, bundle.Tier, gateHash, shotsHash, bundleHash, execOrder);
        string orchHash = T01FirstOutputMatrix.HashHex16(rollup);

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0}|story={1}|tier={2}|steps={3}|allowed={4}|frames={5}|dur={6:F2}s|orch={7}",
            Ns, storyId, bundle.Tier, steps.Length,
            gate.PublishAllowed ? "true" : "false",
            bundle.TotalFrames, bundle.TotalDurationSec, orchHash);

        return new StoryFirstOutputPlan(
            StoryId:                    storyId,
            Tier:                       bundle.Tier,
            GatePrecheckHashHex:        gateHash,
            GatePublishAllowed:         gate.PublishAllowed,
            PerShotDispatchPlans:       shots,
            PerShotDispatchHashHex:     shotsHash,
            BundlePlanHashHex:          bundleHash,
            ExpectedFinalOutputRelPath: bundle.FinalOutputRelPath,
            ExpectedConcatListRelPath:  bundle.ConcatListRelPath,
            ExpectedTotalFrames:        bundle.TotalFrames,
            ExpectedTotalDurationSec:   bundle.TotalDurationSec,
            OrchestrationStepCount:     steps.Length,
            ExecutionOrderCanonical:    execOrder,
            OrchestrationHashHex:       orchHash,
            Steps:                      steps,
            Reason:                     reason);
    }
}

/// <summary>P2.11 — one resolved all-13 aggregate plan.</summary>
public sealed record AllStoriesFirstOutputPlan(
    int                                       StoryCount,
    ImmutableArray<StoryFirstOutputPlan>      PerStoryPlans,
    string                                    PerStoryHashesCanonical, // pipe-joined "storyId=hash"
    string                                    AggregateOrchestrationHashHex,
    int                                       TotalShots,
    int                                       TotalFrames,
    double                                    TotalDurationSec,
    bool                                      AllGatesAllowPublish,
    string                                    Reason);

/// <summary>
/// P2.11 — Pure-static pin of the all-13 first-output orchestration
/// aggregate. Composes <see cref="StoryFirstOutputMatrix.Plan"/> over
/// <see cref="StoryboardShotMatrix.CanonicalStoryIds"/>.
/// </summary>
public static class AllStoriesFirstOutputMatrix
{
    public const string Ns = "cinema.phase2.all-stories-first-output";

    public const int CanonicalStoryCount = 13;

    /// <summary>Build per-story plans for all 13 canonical stories, sorted Ordinal.</summary>
    public static AllStoriesFirstOutputPlan PlanAll()
    {
        var ids = StoryboardShotMatrix.CanonicalStoryIds;
        if (ids.Length != CanonicalStoryCount)
            throw new InvalidOperationException(
                Ns + "|canonical-count-drift|expected=" + CanonicalStoryCount
                   + "|actual=" + ids.Length);

        var planBuilder = ImmutableArray.CreateBuilder<StoryFirstOutputPlan>(ids.Length);
        var hashSb      = new StringBuilder();
        int totalShots  = 0;
        int totalFrames = 0;
        double totalDur = 0.0;
        bool   allAllow = true;
        for (int i = 0; i < ids.Length; i++)
        {
            var p = StoryFirstOutputMatrix.Plan(ids[i]);
            planBuilder.Add(p);
            if (i > 0) hashSb.Append('|');
            hashSb.Append(p.StoryId).Append('=').Append(p.OrchestrationHashHex);
            totalShots  += p.PerShotDispatchPlans.Length;
            totalFrames += p.ExpectedTotalFrames;
            totalDur    += p.ExpectedTotalDurationSec;
            if (!p.GatePublishAllowed) allAllow = false;
        }

        string canon = hashSb.ToString();
        string aggHash = T01FirstOutputMatrix.HashHex16(
            Ns + "|count=" + ids.Length + "|" + canon);

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0}|stories={1}|shots={2}|frames={3}|dur={4:F2}s|allowed={5}|agg={6}",
            Ns, ids.Length, totalShots, totalFrames, totalDur,
            allAllow ? "true" : "false", aggHash);

        return new AllStoriesFirstOutputPlan(
            StoryCount:                    ids.Length,
            PerStoryPlans:                 planBuilder.ToImmutable(),
            PerStoryHashesCanonical:       canon,
            AggregateOrchestrationHashHex: aggHash,
            TotalShots:                    totalShots,
            TotalFrames:                   totalFrames,
            TotalDurationSec:              totalDur,
            AllGatesAllowPublish:          allAllow,
            Reason:                        reason);
    }
}
