// P2.6 — Signed pin of the per-(storyId, shotIndex) Krishna-rig
// scene-instantiation contract for the Bharat Five-Tier cinema
// pipeline. Pure-static, sealed, deterministic.
// Reason-trace Ns: cinema.phase2.krishna-rig.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • P1.13 `KrishnaIdentityRig` ships image-side identity (face
//     PNG + IPAdapter + LoRA + prompt) for 3 chars (krishna, arjuna,
//     narrator). FROZEN canonical surface.
//   • `SharedLibrary.Intelligence.Runtime.Action.V1.DefaultBipedRig`
//     ships a 17-bone pure-static biped armature ("bcp-biped-
//     default-v1") — single rig used for every actor.
//   • P2.3 `StoryboardShotMatrix` ships per-story CAST (6 canonical
//     actors: arjuna, child, guest, host, krishna, narrator) but NOT
//     per-shot speaker pin.
//   • `RiggedArmatureBpyScript` (epic I1) consumes signed Cms+Erm
//     receipts per BEAT to emit Blender Python for one armature.
//     That is the runtime per-frame curve surface — separate from the
//     per-scene rig identity P2.6 pins.
//   • Greenfield for `SharedLibrary/KrishnaRig/` — no per-(storyId,
//     shotIndex) rig instantiation pin existed.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the CONTRACT only. It does NOT load .blend
//   files, does NOT invoke Blender, does NOT emit bone curves, does
//   NOT touch facial morphs / blendshapes / lipsync. The actual
//   Blender dispatch + per-frame curves land at P2.7 (real render);
//   composer wire-in lands at P2.8.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
// P-CLEAN S6: `using SharedLibrary.Identity;` removed (the legacy
// KrishnaIdentityRig moved to DustForTheCinemaOS/CharacterBranches/).
// This file itself moves in S7 as part of the matrix-tangle extraction.
using SharedLibrary.Intelligence.Runtime.Action.V1;
using SharedLibrary.Storyboard;

namespace SharedLibrary.KrishnaRig;

/// <summary>P2.6 — per-story scene-rig palette row (shotIndex → actor + pose).</summary>
public sealed record StorySceneRigPaletteRow(
    string                    StoryId,
    string                    Tier,
    ImmutableArray<string>    PerShotActorIds,
    ImmutableArray<string>    PerShotPoseTags);

/// <summary>P2.6 — one resolved per-scene rig instantiation output.</summary>
public sealed record SceneRigInstantiation(
    string StoryId,
    int    ShotIndex,
    string ActorId,
    string RigName,
    int    BoneCount,
    string PoseTag,
    bool   AnchorAtWorldOrigin,
    string Reason);

/// <summary>
/// P2.6 — Pure-static pin of the per-(storyId, shotIndex) scene-rig
/// instantiation contract. For every shot in P2.3
/// `StoryboardShotMatrix`, a deterministic actor id + symbolic pose
/// tag is pinned. Bone count + rig name are anchored to
/// <see cref="DefaultBipedRig"/> (single biped for all actors).
/// </summary>
public static class StorySceneRigBindingMatrix
{
    public const string Ns = "cinema.phase2.krishna-rig";

    // ───── Canonical actor + pose vocabulary ─────
    public const string ActorArjuna   = "arjuna";
    public const string ActorChild    = "child";
    public const string ActorGuest    = "guest";
    public const string ActorHost     = "host";
    public const string ActorKrishna  = "krishna";
    public const string ActorNarrator = "narrator";

    public const string PoseIdle      = "idle";
    public const string PoseSpeaking  = "speaking";
    public const string PoseListening = "listening";
    public const string PoseBlessing  = "blessing";
    public const string PoseGesturing = "gesturing";

    /// <summary>Single biped rig name (mirrors <see cref="DefaultBipedRig.RigName"/>).</summary>
    public const string RigName       = DefaultBipedRig.RigName; // "bcp-biped-default-v1"

    /// <summary>Bone count of <see cref="DefaultBipedRig"/> — pinned for lint stability.</summary>
    public const int BoneCount        = 17;

    /// <summary>13 per-story palette rows sorted Ordinal by StoryId.</summary>
    public static readonly ImmutableArray<StorySceneRigPaletteRow> Rows =
        ImmutableArray.Create(
            // T01 news (5) — solo narrator, speaking throughout
            Row("T01", "A",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseSpeaking,  PoseGesturing, PoseSpeaking,  PoseSpeaking)),
            // T02 devotional (5) — solo narrator, gesture into reverent stance
            Row("T02", "A",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseGesturing, PoseSpeaking,  PoseBlessing,  PoseSpeaking)),
            // T03 motivational (5) — solo narrator, building energy
            Row("T03", "A",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseSpeaking,  PoseGesturing, PoseGesturing, PoseGesturing)),
            // T04 storytelling (8) — solo narrator across long arc
            Row("T04", "B",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator,
                       ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseGesturing, PoseSpeaking,  PoseGesturing,
                       PoseIdle,      PoseSpeaking,  PoseGesturing, PoseGesturing)),
            // T05 podcast (10) — host + guest alternating
            Row("T05", "B",
                Actors(ActorHost,     ActorGuest,    ActorHost,     ActorGuest,
                       ActorHost,     ActorGuest,    ActorHost,     ActorGuest,
                       ActorHost,     ActorGuest),
                Poses (PoseSpeaking,  PoseListening, PoseSpeaking,  PoseSpeaking,
                       PoseListening, PoseSpeaking,  PoseSpeaking,  PoseSpeaking,
                       PoseListening, PoseSpeaking)),
            // T06 history (8) — solo narrator, reflective
            Row("T06", "B",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator,
                       ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseIdle,      PoseGesturing, PoseIdle,
                       PoseSpeaking,  PoseGesturing, PoseIdle,      PoseSpeaking)),
            // T07 mythology (5) — narrator opens, Krishna+Arjuna dialogue
            Row("T07", "C",
                Actors(ActorNarrator, ActorArjuna,   ActorKrishna,  ActorArjuna,   ActorKrishna),
                Poses (PoseSpeaking,  PoseListening, PoseBlessing,  PoseGesturing, PoseBlessing)),
            // T08 kids (5) — child + narrator alternating
            Row("T08", "C",
                Actors(ActorChild,    ActorNarrator, ActorChild,    ActorNarrator, ActorChild),
                Poses (PoseSpeaking,  PoseSpeaking,  PoseGesturing, PoseSpeaking,  PoseGesturing)),
            // T09 explainer (5) — solo narrator, clear pacing
            Row("T09", "C",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseGesturing, PoseSpeaking,  PoseGesturing, PoseSpeaking)),
            // T10 reflection (5) — solo narrator, inward
            Row("T10", "C",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseIdle,      PoseIdle,      PoseSpeaking,  PoseIdle)),
            // T11 festival (5) — solo narrator, joyful gestures
            Row("T11", "C",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseGesturing, PoseGesturing, PoseSpeaking,  PoseGesturing)),
            // T12 folk (5) — solo narrator
            Row("T12", "C",
                Actors(ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator, ActorNarrator),
                Poses (PoseSpeaking,  PoseGesturing, PoseSpeaking,  PoseSpeaking,  PoseSpeaking)),
            // T13 children (5) — narrator opens, child carries
            Row("T13", "C",
                Actors(ActorNarrator, ActorChild,    ActorChild,    ActorChild,    ActorChild),
                Poses (PoseSpeaking,  PoseGesturing, PoseSpeaking,  PoseGesturing, PoseGesturing))
        );

    private static StorySceneRigPaletteRow Row(
        string storyId, string tier,
        ImmutableArray<string> actors, ImmutableArray<string> poses)
        => new(storyId, tier, actors, poses);

    private static ImmutableArray<string> Actors(params string[] a) => a.ToImmutableArray();
    private static ImmutableArray<string> Poses (params string[] p) => p.ToImmutableArray();

    /// <summary>Lookup by StoryId. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static StorySceneRigPaletteRow For(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        foreach (var r in Rows)
            if (string.Equals(r.StoryId, storyId, StringComparison.Ordinal)) return r;
        throw new KeyNotFoundException(Ns + "|story-unknown|" + storyId);
    }

    /// <summary>
    /// Resolve a deterministic rig instantiation for one shot. Pure-
    /// static — no .blend load, no Blender call, no bone curves. The
    /// downstream Blender dispatcher (P2.7) consumes this binding.
    /// </summary>
    public static SceneRigInstantiation Bind(string storyId, int shotIndex)
    {
        var row = For(storyId);
        if (shotIndex < 0 || shotIndex >= row.PerShotActorIds.Length)
            throw new ArgumentOutOfRangeException(nameof(shotIndex),
                Ns + "|shot-index-out-of-range|story=" + storyId
                   + "|index=" + shotIndex + "|count=" + row.PerShotActorIds.Length);
        var actor = row.PerShotActorIds[shotIndex];
        var pose  = row.PerShotPoseTags[shotIndex];
        return new SceneRigInstantiation(
            StoryId:             storyId,
            ShotIndex:           shotIndex,
            ActorId:             actor,
            RigName:             RigName,
            BoneCount:           BoneCount,
            PoseTag:             pose,
            AnchorAtWorldOrigin: true,
            Reason:              Ns + "|bind|story=" + storyId + "|shot=" + shotIndex
                                    + "|actor=" + actor + "|pose=" + pose
                                    + "|rig=" + RigName);
    }

    /// <summary>Canonical StoryIds sorted Ordinal (13 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        Rows.Select(r => r.StoryId)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Canonical actor vocabulary sorted Ordinal (6 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalActorIds =
        ImmutableArray.Create(
            ActorArjuna, ActorChild, ActorGuest, ActorHost, ActorKrishna, ActorNarrator);

    /// <summary>Canonical pose vocabulary sorted Ordinal (5 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalPoseTags =
        ImmutableArray.Create(
            PoseBlessing, PoseGesturing, PoseIdle, PoseListening, PoseSpeaking);
}
