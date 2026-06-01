// P2.10 — Signed pin of the T01-News first-output END-TO-END
// orchestration. Fuses P2.7 per-shot Blender dispatch + P2.8 ffmpeg
// concat mux + P2.9 legal publish-gate into ONE deterministic plan
// + signed receipt for the first of 13 cinema outputs.
//
// Pure-static, sealed, deterministic. Reason-trace Ns:
// cinema.phase2.t01-first-output.
//
// AUDIT (Rule 13):
//   • P2.7 `BlenderShotDispatchMatrix.PlanAll("T01")` → 5 ordered
//     per-shot dispatch plans (TierA, narrator-cast).
//   • P2.8 `StoryOutputBundleMatrix.Plan("T01")` → bundle plan
//     (concat-list + final.mp4 + canonical ffmpeg argv).
//   • P2.9 `LegalPublishGateMatrix.Plan("T01")` → gate decision
//     (PASS today; full P1.14 6-cat set required).
//   • Greenfield zone for `SharedLibrary/FirstOutput/`.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the deterministic ORCHESTRATION CONTRACT —
//   execution order, per-shot exit criteria, mux step, expected
//   final-output path + total frames + total duration. The actual
//   pixel render is the Live half (`T01FirstOutputRunner`),
//   env-gated `RUN_REAL_T01=1` and excluded from Vow-11 charter.
//   Until live execution on the Blender-equipped box completes,
//   the final-output content hash is NOT charter-pinned (matches
//   P2.7 #1 deferral).

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.LegalGate;
using SharedLibrary.RenderDispatch;
using SharedLibrary.StoryBundle;

namespace SharedLibrary.FirstOutput;

/// <summary>P2.10 — one resolved T01 first-output orchestration step.</summary>
public sealed record T01OrchestrationStep(
    int    Ordinal,
    string Kind,         // "gate" | "shot" | "mux"
    string Key,          // gate: "T01"; shot: ShotKey; mux: "T01-mux"
    string ContractHashHex,
    string Reason);

/// <summary>P2.10 — one resolved T01 first-output END-TO-END plan.</summary>
public sealed record T01FirstOutputPlan(
    string                              StoryId,
    string                              Tier,
    string                              GatePrecheckHashHex,
    bool                                GatePublishAllowed,
    ImmutableArray<BlenderShotDispatchPlan> PerShotDispatchPlans,
    string                              PerShotDispatchHashHex,
    string                              BundlePlanHashHex,
    string                              ExpectedFinalOutputRelPath,
    string                              ExpectedConcatListRelPath,
    int                                 ExpectedTotalFrames,
    double                              ExpectedTotalDurationSec,
    int                                 OrchestrationStepCount,
    string                              ExecutionOrderCanonical,
    ImmutableArray<T01OrchestrationStep> Steps,
    string                              Reason);

/// <summary>
/// P2.10 — Pure-static pin of the T01 first-output orchestration
/// contract. Fuses P2.7 + P2.8 + P2.9 into a single ordered plan
/// that the Live runner walks in lock-step.
/// </summary>
public static class T01FirstOutputMatrix
{
    public const string Ns      = "cinema.phase2.t01-first-output";
    public const string StoryId = "T01";

    public const string StepKindGate = "gate";
    public const string StepKindShot = "shot";
    public const string StepKindMux  = "mux";

    private const int HashPrefixHexChars = 16;

    /// <summary>Build the T01 first-output orchestration plan.</summary>
    public static T01FirstOutputPlan Plan()
    {
        // ---- Upstream contracts ----
        var gate   = LegalPublishGateMatrix.Plan(StoryId);
        var bundle = StoryOutputBundleMatrix.Plan(StoryId);
        var shots  = BlenderShotDispatchMatrix.PlanAll(StoryId);

        // ---- Hashes (16-hex Blake2b prefix) ----
        string gateHash   = HashHex16(GatePrecheckContent(gate));
        string shotsHash  = HashHex16(PerShotDispatchContent(shots));
        string bundleHash = HashHex16(LegalPublishGateMatrix.BundleContractContent(bundle));

        // ---- Step list: gate, shot-01..shot-N, mux ----
        var stepBuilder = ImmutableArray.CreateBuilder<T01OrchestrationStep>(
            shots.Length + 2);

        stepBuilder.Add(new T01OrchestrationStep(
            Ordinal:         1,
            Kind:            StepKindGate,
            Key:             StoryId,
            ContractHashHex: gateHash,
            Reason:          Ns + "|step=gate|story=" + StoryId
                              + "|decision=" + gate.GateDecision
                              + "|allowed=" + (gate.PublishAllowed ? "true" : "false")));

        for (int i = 0; i < shots.Length; i++)
        {
            var s = shots[i];
            string shotHash = HashHex16(PerShotContent(s));
            stepBuilder.Add(new T01OrchestrationStep(
                Ordinal:         2 + i,
                Kind:            StepKindShot,
                Key:             s.ShotKey,
                ContractHashHex: shotHash,
                Reason:          Ns + "|step=shot|shot=" + s.ShotKey
                                  + "|frames=" + s.FrameCount.ToString(CultureInfo.InvariantCulture)
                                  + "|out=" + s.OutputRelPath));
        }

        stepBuilder.Add(new T01OrchestrationStep(
            Ordinal:         2 + shots.Length,
            Kind:            StepKindMux,
            Key:             StoryId + "-mux",
            ContractHashHex: bundleHash,
            Reason:          Ns + "|step=mux|story=" + StoryId
                              + "|final=" + bundle.FinalOutputRelPath
                              + "|frames=" + bundle.TotalFrames.ToString(CultureInfo.InvariantCulture)));

        var steps = stepBuilder.ToImmutable();

        // ---- Execution-order canonical: pipe-joined step keys ----
        string execOrder = string.Join("|", steps.Select(x => x.Kind + ":" + x.Key));

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0}|story={1}|tier={2}|steps={3}|allowed={4}|frames={5}|dur={6:F2}s",
            Ns, StoryId, bundle.Tier, steps.Length,
            gate.PublishAllowed ? "true" : "false",
            bundle.TotalFrames, bundle.TotalDurationSec);

        return new T01FirstOutputPlan(
            StoryId:                    StoryId,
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
            Steps:                      steps,
            Reason:                     reason);
    }

    // ───────────────────────────────────────────────────────────────
    // Canonical content strings (deterministic hash inputs).
    // ───────────────────────────────────────────────────────────────

    public static string GatePrecheckContent(LegalPublishGatePlan gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|story={1}|tier={2}|bundle={3}|legal={4}|reqcats={5}|decision={6}|allowed={7}",
            LegalPublishGateMatrix.Ns,
            gate.StoryId, gate.Tier,
            gate.BundleContractHashHex,
            gate.LegalManifestHashHex,
            gate.RequiredCategoriesHashHex,
            gate.GateDecision,
            gate.PublishAllowed ? "true" : "false");
    }

    public static string PerShotContent(BlenderShotDispatchPlan shot)
    {
        ArgumentNullException.ThrowIfNull(shot);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|shot={1}|fps={2}|w={3}|h={4}|dur={5:F2}|frames={6}|seed={7}|out={8}|argv={9}",
            BlenderShotDispatchMatrix.Ns,
            shot.ShotKey, shot.Fps, shot.Width, shot.Height,
            shot.DurationSec, shot.FrameCount, shot.Seed,
            shot.OutputRelPath, shot.ArgvCanonical);
    }

    public static string PerShotDispatchContent(ImmutableArray<BlenderShotDispatchPlan> shots)
    {
        if (shots.IsDefault) throw new ArgumentNullException(nameof(shots));
        var sb = new StringBuilder();
        sb.Append(BlenderShotDispatchMatrix.Ns).Append("|count=").Append(shots.Length);
        foreach (var s in shots.OrderBy(x => x.ShotIndex))
        {
            sb.Append('|').Append(PerShotContent(s));
        }
        return sb.ToString();
    }

    // ───────────────────────────────────────────────────────────────
    // Hash helper — first 16 hex chars of Blake2b-256 over UTF-8.
    // ───────────────────────────────────────────────────────────────

    public static string HashHex16(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest)[..HashPrefixHexChars];
    }
}
