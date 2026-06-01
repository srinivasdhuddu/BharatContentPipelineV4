# KRISHNA-RIG RUNBOOK (P2.6)

**Ns:** `cinema.phase2.krishna-rig`
**Schema:** `cinema.krishna-rig.manifest.v1`
**Parent plan:** `/memories/repo/PHASE_2_SUBPLAN.md` (P2.6 row)
**Status:** Per-shot scene-rig instantiation contract LOCKED.
Blender dispatch + bone curves + lipsync = P2.7 / P2.8.

---

## §1 — Per-story per-shot rig instantiation (13 rows)

Each row pins a deterministic (actor, pose) per shot. Bone count
+ rig name are anchored to
`SharedLibrary.Intelligence.Runtime.Action.V1.DefaultBipedRig`
(`bcp-biped-default-v1`, 17 bones).

Actor vocabulary: `arjuna | child | guest | host | krishna | narrator`.
Pose vocabulary:  `blessing | gesturing | idle | listening | speaking`.

| StoryId | Tier | Per-shot (actor / pose) |
|---------|------|-------------------------|
| T01     | A    | narrator/speaking → narrator/speaking → narrator/gesturing → narrator/speaking → narrator/speaking |
| T02     | A    | narrator/speaking → narrator/gesturing → narrator/speaking → narrator/blessing → narrator/speaking |
| T03     | A    | narrator/speaking → narrator/speaking → narrator/gesturing → narrator/gesturing → narrator/gesturing |
| T04     | B    | narrator/speaking → gesturing → speaking → gesturing → idle → speaking → gesturing → gesturing |
| T05     | B    | host/speaking → guest/listening → host/speaking → guest/speaking → host/listening → guest/speaking → host/speaking → guest/speaking → host/listening → guest/speaking |
| T06     | B    | narrator/speaking → idle → gesturing → idle → speaking → gesturing → idle → speaking |
| T07     | C    | narrator/speaking → arjuna/listening → krishna/blessing → arjuna/gesturing → krishna/blessing |
| T08     | C    | child/speaking → narrator/speaking → child/gesturing → narrator/speaking → child/gesturing |
| T09     | C    | narrator/speaking → gesturing → speaking → gesturing → speaking |
| T10     | C    | narrator/speaking → idle → idle → speaking → idle |
| T11     | C    | narrator/speaking → gesturing → gesturing → speaking → gesturing |
| T12     | C    | narrator/speaking → gesturing → speaking → speaking → speaking |
| T13     | C    | narrator/speaking → child/gesturing → child/speaking → child/gesturing → child/gesturing |

**Shot count alignment:** Every row has
`PerShotActorIds.Length == PerShotPoseTags.Length ==
StoryboardShotMatrix.For(storyId).ShotCount` (5, 8 or 10).

**Cast alignment:** Every distinct per-shot actor for a row is a
subset of `StoryboardShotMatrix.For(storyId).ActorCast`.

---

## §2 — Operator workflow

1. For each shot in P2.3 `StoryboardShotMatrix.For(storyId)`, call
   `StorySceneRigBindingMatrix.Bind(storyId, shotIndex)` →
   `SceneRigInstantiation` carrying the pinned actor + pose + rig.
2. (P2.7) Blender dispatcher consumes the binding:
   - Loads `DefaultBipedRig.Build()` armature (17 bones).
   - Applies P1.13 identity (face PNG + IPAdapter + LoRA) for the
     bound actor.
   - Resolves the symbolic `PoseTag` to a pose-library entry +
     runtime `RiggedArmatureBpyScript` bone curves per beat.
3. Sign the resulting per-output instantiation via
   `KrishnaRigInstantiationReceiptSigner.Sign` (D=2753, E=17,
   N=3233 for fixtures).

---

## §3 — Smoke probes

- `dotnet test --filter "FullyQualifiedName~IntegrationTests.KrishnaRig.StorySceneRigBindingMatrixTests"` → 50+ cases.
- T07 mythology probe: shots 2 + 4 carry Krishna/blessing.
- T05 podcast probe: 5 host shots + 5 guest shots alternating.
- Every actor across all rows ∈ `StoryboardShotMatrix.CanonicalActors`.

---

## §4 — Wiring (upstream / downstream)

- **Upstream:** P2.3 `StoryboardShotMatrix` (shot count + cast);
  P1.13 `KrishnaIdentityRig` (image-side identity for krishna +
  arjuna + narrator); `DefaultBipedRig` (17-bone armature).
- **Downstream:** P2.7 real Blender render dispatch (consumes
  the binding to load armature + apply identity + resolve pose +
  emit bone curves per beat via `RiggedArmatureBpyScript`); P2.8
  composer wires the per-shot rig instantiation into the prod
  publish path.

---

## §5 — Honest Deferrals (Vow-12)

1. **No Blender invocation** in P2.6. `.blend` files are NOT
   loaded. No `bpy` execution. Contract-only.
2. **No bone curves.** `RiggedArmatureBpyScript` (epic I1) is the
   runtime per-beat curve surface — outside P2.6. Pose is symbolic
   string, not animation data.
3. **No facial morphs / blendshapes / lipsync.** Lipsync wiring
   = P2.7+ via the LipSyncAnimator service.
4. **Single biped rig** (`bcp-biped-default-v1`, 17 bones) for all
   6 actors. Per-character rigs (Krishna's peacock-feather hat as
   separate mesh; child's smaller proportions) = future refinement.
5. **One actor per shot.** Multi-character framing in the same shot
   (e.g. T07 Krishna + Arjuna both visible during dialogue) is
   flattened to the speaker; multi-character compositing = Phase 5+.
6. **World-origin anchor for every shot.** Scene-graph placement +
   per-shot blocking (left/right of frame, distance to camera) =
   future refinement.
7. **Identity-actor coverage gap.** P1.13 `KrishnaIdentityRig`
   ships identity for krishna + arjuna + narrator only. T05 host
   + guest + T08/T13 child use the biped rig WITHOUT a P1.13
   identity pin — identity for these 3 actors = Phase 4 or later.
   Pinned-but-revisable.

---

## §6 — Triggers (Charter Rule 3 — 2-phrase ritual)

- `brother proceed p2.6 krishna rig live`   (authorize — FIRED 2026-05-14)
- `brother lock p2.6 krishna rig live`      (ACK — awaiting)

Parent (only when P2.1..P2.12 all ACK'd):
`brother lock phase 2 cinema first done`
