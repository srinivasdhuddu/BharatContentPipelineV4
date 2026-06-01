// P2.7 — Signed pin of the per-(storyId, shotIndex) Blender 5.1 +
// EEVEE-Next render-dispatch contract for the Bharat Five-Tier
// cinema pipeline. Pure-static, sealed, deterministic.
// Reason-trace Ns: cinema.phase2.render-dispatch.
//
// AUDIT (2026-05-18, audit-before-draft Rule 13):
//   • `SharedLibrary.Cinematic3D.CinematicSaga` ships `IBlenderRunner`
//     + `FakeBlenderRunner` from the Innovation-Lock era. That seam
//     hashes a canonical key with SHA-256; it does NOT pin per-story
//     frame ranges, seeds, output paths, or invoke real Blender.
//   • `SharedLibrary.Contracts.Render.V1` + `MessageCatalog` define
//     `BlenderRenderSceneCommand`/`...CharacterCommand` wire shapes
//     but their producer `CinematicRenderService` routes only — no
//     subprocess execution.
//   • `HeuristicRenderJobDispatcher` comment explicitly says "actual
//     engine call lands in CinematicRenderService when its
//     IRenderEngine implementations" — stubbed today.
//   • P1.12 `GpuHostManifestReceipt` pins the Blender 5.1 + EEVEE-
//     Next host capability matrix, but has no dispatch callsite.
//   • Greenfield for `SharedLibrary/RenderDispatch/`.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins (1) the deterministic per-shot dispatch
//   PLAN (frame range, seed, argv canonical, output path), and (2)
//   the signed manifest receipt that downstream stages must obey.
//   It does NOT invoke a Blender subprocess (that lives in the
//   `SharedLibrary/RenderDispatch/Live/` half, Vow-11-excluded).
//   It does NOT mux audio (P2.8 composer). It does NOT verify
//   rendered output bytes — the dispatch math is signed, not the
//   pixels. T02 closure here = plan math + manifest are byte-exact;
//   live render bytes deterministic on a Blender-equipped box.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.KrishnaRig;
using SharedLibrary.MotifBinding;
using SharedLibrary.Storyboard;
using SharedLibrary.Voice;

namespace SharedLibrary.RenderDispatch;

/// <summary>P2.7 — one resolved per-shot Blender dispatch plan.</summary>
public sealed record BlenderShotDispatchPlan(
    string StoryId,
    string Tier,
    int    ShotIndex,
    string ShotKey,
    int    Fps,
    int    Width,
    int    Height,
    double DurationSec,
    int    FrameCount,
    int    FrameStart,
    int    FrameEnd,
    int    Seed,
    string RigName,
    int    BoneCount,
    string ActorId,
    string PoseTag,
    string MotifId,
    string CameraMove,
    string OutputRelPath,
    string ArgvCanonical,
    string Reason);

/// <summary>
/// P2.7 — Pure-static pin of the per-(storyId, shotIndex) Blender
/// dispatch plan. Fuses P2.3 (shot count, tier, camera cycle) +
/// P2.4 (per-beat target duration) + P2.5 (motif id) + P2.6 (rig
/// instantiation) + P1.12 host caps (resolution / fps canon) into
/// one signed plan per shot.
///
/// Same (storyId, shotIndex) → byte-identical plan. Seed derivation
/// is FNV-1a-32 over `Ns|storyId|shotIndex` so a runtime JobId does
/// not need to enter the contract: a live driver MAY xor `JobId`
/// into the seed at the call boundary (out of scope here).
/// </summary>
public static class BlenderShotDispatchMatrix
{
    public const string Ns = "cinema.phase2.render-dispatch";

    /// <summary>Canonical fps (mirrors `CinematicSaga` default).</summary>
    public const int Fps = 30;

    /// <summary>Canonical 1080p width.</summary>
    public const int Width = 1920;

    /// <summary>Canonical 1080p height.</summary>
    public const int Height = 1080;

    /// <summary>Blender executable name (canonical; live driver resolves PATH).</summary>
    public const string BlenderExe = "blender";

    /// <summary>Repo-relative bpy script path.</summary>
    public const string BpyScriptRelPath = "tools/render/render_shot.py";

    /// <summary>Repo-relative renders output root.</summary>
    public const string OutputRoot = "renders";

    /// <summary>Lookup all dispatch plans for a story (sorted by ShotIndex 0..N-1).</summary>
    public static ImmutableArray<BlenderShotDispatchPlan> PlanAll(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        var board  = StoryboardShotMatrix.For(storyId);
        var voice  = TeluguVoiceBeatBudgetMatrix.For(storyId);
        var rigRow = StorySceneRigBindingMatrix.For(storyId);
        var motRow = StoryMotifBindingMatrix.For(storyId);

        int shotCount = board.ShotCount;
        if (rigRow.PerShotActorIds.Length != shotCount)
            throw new InvalidOperationException(
                Ns + "|shot-count-misalign-rig|story=" + storyId
                   + "|board=" + shotCount + "|rig=" + rigRow.PerShotActorIds.Length);
        if (motRow.PerShotMotifIds.Length != shotCount)
            throw new InvalidOperationException(
                Ns + "|shot-count-misalign-motif|story=" + storyId
                   + "|board=" + shotCount + "|motif=" + motRow.PerShotMotifIds.Length);
        if (board.CameraCycle.Length != shotCount)
            throw new InvalidOperationException(
                Ns + "|shot-count-misalign-camera|story=" + storyId
                   + "|board=" + shotCount + "|camera=" + board.CameraCycle.Length);

        double perBeatSec = voice.PerBeatTargetSec;
        int frameCount    = (int)Math.Round(perBeatSec * Fps, MidpointRounding.AwayFromZero);
        if (frameCount <= 0)
            throw new InvalidOperationException(
                Ns + "|frame-count-nonpositive|story=" + storyId
                   + "|perBeatSec=" + perBeatSec.ToString("F4", CultureInfo.InvariantCulture));

        var b = ImmutableArray.CreateBuilder<BlenderShotDispatchPlan>(shotCount);
        for (int i = 0; i < shotCount; i++)
        {
            int    frameStart = i * frameCount;
            int    frameEnd   = frameStart + frameCount - 1;
            int    seed       = DeriveSeed(storyId, i);
            string actor      = rigRow.PerShotActorIds[i];
            string pose       = rigRow.PerShotPoseTags[i];
            string motif      = motRow.PerShotMotifIds[i];
            string camera     = board.CameraCycle[i];
            string shotKey    = storyId + "-shot-" + i.ToString("D2", CultureInfo.InvariantCulture);
            string outRel     = OutputRoot + "/" + storyId + "/shot_"
                              + i.ToString("D2", CultureInfo.InvariantCulture) + ".mp4";
            string argv       = BuildArgvCanonical(
                storyId, i, frameStart, frameEnd, seed,
                actor, pose, motif, camera, outRel);
            string reason     = Ns + "|plan|story=" + storyId + "|shot=" + i
                                  + "|frames=[" + frameStart + "," + frameEnd + "]"
                                  + "|seed=" + seed
                                  + "|actor=" + actor
                                  + "|pose=" + pose
                                  + "|motif=" + motif
                                  + "|camera=" + camera
                                  + "|out=" + outRel;
            b.Add(new BlenderShotDispatchPlan(
                StoryId:        storyId,
                Tier:           board.Tier,
                ShotIndex:      i,
                ShotKey:        shotKey,
                Fps:            Fps,
                Width:          Width,
                Height:         Height,
                DurationSec:    perBeatSec,
                FrameCount:     frameCount,
                FrameStart:     frameStart,
                FrameEnd:       frameEnd,
                Seed:           seed,
                RigName:        StorySceneRigBindingMatrix.RigName,
                BoneCount:      StorySceneRigBindingMatrix.BoneCount,
                ActorId:        actor,
                PoseTag:        pose,
                MotifId:        motif,
                CameraMove:     camera,
                OutputRelPath:  outRel,
                ArgvCanonical:  argv,
                Reason:         reason));
        }
        return b.MoveToImmutable();
    }

    /// <summary>Lookup the single dispatch plan for (storyId, shotIndex).</summary>
    public static BlenderShotDispatchPlan Plan(string storyId, int shotIndex)
    {
        var plans = PlanAll(storyId);
        if (shotIndex < 0 || shotIndex >= plans.Length)
            throw new ArgumentOutOfRangeException(nameof(shotIndex),
                Ns + "|shot-index-out-of-range|story=" + storyId
                   + "|index=" + shotIndex + "|count=" + plans.Length);
        return plans[shotIndex];
    }

    /// <summary>
    /// Deterministic 32-bit non-negative seed from (storyId, shotIndex)
    /// using FNV-1a-32 over <c>Ns|storyId|shotIndex</c>. Pure-static.
    /// </summary>
    public static int DeriveSeed(string storyId, int shotIndex)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        unchecked
        {
            uint h = 2166136261u;                 // FNV-1a 32-bit offset
            const uint prime = 16777619u;
            foreach (char c in Ns) { h ^= c; h *= prime; }
            h ^= (uint)'|'; h *= prime;
            foreach (char c in storyId) { h ^= c; h *= prime; }
            h ^= (uint)'|'; h *= prime;
            string idx = shotIndex.ToString(CultureInfo.InvariantCulture);
            foreach (char c in idx) { h ^= c; h *= prime; }
            return (int)(h & 0x7FFFFFFFu);        // guaranteed non-negative
        }
    }

    /// <summary>
    /// Canonical Blender argv string. Tokens are joined with '|' for
    /// stability (no commas inside any token). The live driver MUST
    /// split on '|' to reconstruct the argv vector byte-for-byte.
    /// </summary>
    public static string BuildArgvCanonical(
        string storyId,
        int    shotIndex,
        int    frameStart,
        int    frameEnd,
        int    seed,
        string actorId,
        string poseTag,
        string motifId,
        string cameraMove,
        string outputRelPath)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        ArgumentNullException.ThrowIfNull(actorId);
        ArgumentNullException.ThrowIfNull(poseTag);
        ArgumentNullException.ThrowIfNull(motifId);
        ArgumentNullException.ThrowIfNull(cameraMove);
        ArgumentNullException.ThrowIfNull(outputRelPath);

        var sb = new StringBuilder(256);
        sb.Append(BlenderExe);
        sb.Append('|').Append("--background");
        sb.Append('|').Append("--python");
        sb.Append('|').Append(BpyScriptRelPath);
        sb.Append('|').Append("--");
        sb.Append('|').Append("--story").Append('|').Append(storyId);
        sb.Append('|').Append("--shot").Append('|').Append(shotIndex.ToString(CultureInfo.InvariantCulture));
        sb.Append('|').Append("--frame-start").Append('|').Append(frameStart.ToString(CultureInfo.InvariantCulture));
        sb.Append('|').Append("--frame-end").Append('|').Append(frameEnd.ToString(CultureInfo.InvariantCulture));
        sb.Append('|').Append("--fps").Append('|').Append(Fps.ToString(CultureInfo.InvariantCulture));
        sb.Append('|').Append("--width").Append('|').Append(Width.ToString(CultureInfo.InvariantCulture));
        sb.Append('|').Append("--height").Append('|').Append(Height.ToString(CultureInfo.InvariantCulture));
        sb.Append('|').Append("--seed").Append('|').Append(seed.ToString(CultureInfo.InvariantCulture));
        sb.Append('|').Append("--rig").Append('|').Append(StorySceneRigBindingMatrix.RigName);
        sb.Append('|').Append("--actor").Append('|').Append(actorId);
        sb.Append('|').Append("--pose").Append('|').Append(poseTag);
        sb.Append('|').Append("--motif").Append('|').Append(motifId);
        sb.Append('|').Append("--camera").Append('|').Append(cameraMove);
        sb.Append('|').Append("--out").Append('|').Append(outputRelPath);
        return sb.ToString();
    }

    /// <summary>Canonical StoryIds sorted Ordinal (13 entries; mirrors P2.3/P2.6).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        StoryboardShotMatrix.CanonicalStoryIds;
}
