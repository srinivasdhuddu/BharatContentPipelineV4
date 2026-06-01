# REAL_RENDER_RUNBOOK — P2.7

**Ns:** `cinema.phase2.render-dispatch`
**Schema:** `cinema.render-dispatch.manifest.v1`
**Charter sub-item:** Phase 2 sub-item P2.7 — *Real Blender 5.1 +
EEVEE-Next render dispatch* (T02 baseline-43 closure point).

This runbook documents the per-(storyId, shotIndex) Blender render
dispatch contract pinned by
`SharedLibrary.RenderDispatch.BlenderShotDispatchMatrix`, plus the
live subprocess driver and minimal bpy script that consume that
contract on a Blender-equipped machine.

---

## §1 Dispatch math

For every shot of every story (76 shots total across T01..T13),
the dispatch matrix derives:

| Field | Source | Value |
|---|---|---|
| `Fps` | canonical | `30` |
| `Width` × `Height` | canonical | `1920 × 1080` |
| `DurationSec` | P2.4 `TeluguVoiceBeatBudgetMatrix.PerBeatTargetSec` | per-story |
| `FrameCount` | `round(DurationSec × Fps)` | per-story |
| `FrameStart`, `FrameEnd` | cumulative per shotIndex | per-shot |
| `Seed` | FNV-1a-32 over `Ns\|storyId\|shotIndex` | per-shot, deterministic |
| `RigName`, `BoneCount` | P2.6 `StorySceneRigBindingMatrix` | `bcp-biped-default-v1`, `17` |
| `ActorId`, `PoseTag` | P2.6 per-shot binding | per-shot |
| `MotifId` | P2.5 `StoryMotifBindingMatrix` | per-shot |
| `CameraMove` | P2.3 `StoryboardShotMatrix.CameraCycle` | per-shot |
| `OutputRelPath` | `renders/{StoryId}/shot_{ii}.mp4` | per-shot |
| `ArgvCanonical` | tokens joined with `\|` | per-shot |

**Same `(storyId, shotIndex)` → byte-identical `BlenderShotDispatchPlan`.**

### Per-story totals (derived from P2.4 PerBeatTargetSec × 30 fps)

| Story | Tier | Shots | Per-shot frames | Total frames | Total sec |
|---|---|---|---|---|---|
| T01 | A | 5  | 180 | 900  | 30.0 |
| T02 | A | 5  | 180 | 900  | 30.0 |
| T03 | A | 5  | 180 | 900  | 30.0 |
| T04 | B | 8  | 225 | 1800 | 60.0 |
| T05 | B | 10 | 270 | 2700 | 90.0 |
| T06 | B | 8  | 225 | 1800 | 60.0 |
| T07 | C | 5  | 180 | 900  | 30.0 |
| T08 | C | 5  | 180 | 900  | 30.0 |
| T09 | C | 5  | 180 | 900  | 30.0 |
| T10 | C | 5  | 180 | 900  | 30.0 |
| T11 | C | 5  | 180 | 900  | 30.0 |
| T12 | C | 5  | 180 | 900  | 30.0 |
| T13 | C | 5  | 180 | 900  | 30.0 |
| **Total** | — | **76** | — | **14400** | **480.0** |

### Canonical vocabulary (per-shot binding draws from these)

| Vocabulary | Source | Tokens |
|---|---|---|
| Actors | P2.6 | `arjuna`, `child`, `guest`, `host`, `krishna`, `narrator` |
| Poses | P2.6 | `blessing`, `gesturing`, `idle`, `listening`, `speaking` |
| Motifs | P1.10 via P2.5 | `anger.brass`, `calm.river`, `fear.tremor`, `grief.still`, `hope.dawn`, `joy.bound`, `tension.coil`, `wonder.arc` |
| Camera moves | P2.3 | `close-up`, `establishing`, `medium`, `over-shoulder`, `wide` |

---

## §2 Operator workflow

### 2.1 Offline (charter, no Blender needed)

```csharp
using SharedLibrary.RenderDispatch;
using SharedLibrary.Receipts;
using System.Numerics;

// Build the per-shot plan list deterministically.
var plans = BlenderShotDispatchMatrix.PlanAll("T07");
foreach (var p in plans)
    Console.WriteLine(p.Reason);

// Build the signed manifest.
var receipt = new RenderDispatchManifestReceipt(
    Schema:                          RenderDispatchManifestReceipt.SchemaTag,
    StoryId:                         "T07",
    Tier:                            plans[0].Tier,
    Fps:                             BlenderShotDispatchMatrix.Fps,
    Width:                           BlenderShotDispatchMatrix.Width,
    Height:                          BlenderShotDispatchMatrix.Height,
    ShotCount:                       plans.Length,
    PerShotFrameCount:               plans[0].FrameCount,
    TotalFrames:                     plans.Sum(p => p.FrameCount),
    TotalDurationSec:                plans.Sum(p => p.DurationSec),
    PerShotSeedsCanonicalCsv:        string.Join(",", plans.Select(p => p.Seed)),
    PerShotArgvHashesCanonicalCsv:   string.Join(",", plans.Select(p =>
        RenderDispatchManifestReceiptSigner.ArgvHashHex(p.ArgvCanonical))),
    PerShotOutputPathsCanonicalCsv:  string.Join(",", plans.Select(p => p.OutputRelPath)),
    DistinctActorIdsCanonicalCsv:    "...", // see signer helpers in test
    DistinctPoseTagsCanonicalCsv:    "...",
    DistinctMotifIdsCanonicalCsv:    "...",
    DistinctCameraMovesCanonicalCsv: "...",
    GeneratedAtUtcIso:               "2026-05-18T12:00:00Z",
    OperatorId:                      "ops-cinema",
    ContentHashBlake2b:              "",
    SignatureHex:                    "");

var signed = RenderDispatchManifestReceiptSigner.Sign(receipt, d, e, n);
RenderDispatchManifestReceiptSigner.Verify(signed, e, n); // -> true
```

### 2.2 Live (Blender-equipped box)

```bash
export RUN_REAL_BLENDER=1
export BCP_BLENDER_EXE=/path/to/blender
dotnet test tests/IntegrationTests \
    --filter "FullyQualifiedName~RenderDispatch.Live"
```

The live driver invokes:

```
blender --background --python tools/render/render_shot.py -- <argv from plan>
```

Output lands at `<repo>/renders/<StoryId>/shot_<ii>.mp4`.

---

## §3 Smoke

```bash
# Charter slice (no Blender needed).
dotnet test tests/IntegrationTests \
    --filter "FullyQualifiedName~RenderDispatch&FullyQualifiedName!~Live"

# Expect: ≥80 passed, 0 failed, 0 skipped.
```

---

## §4 Wiring

**Upstream contracts P2.7 consumes:**

| Source | Surface | Role |
|---|---|---|
| P2.3 | `StoryboardShotMatrix` | Shot count, tier, camera cycle |
| P2.4 | `TeluguVoiceBeatBudgetMatrix` | Per-beat target seconds |
| P2.5 | `StoryMotifBindingMatrix` | Per-shot motif id |
| P2.6 | `StorySceneRigBindingMatrix` | Per-shot actor + pose, rig name, bone count |
| P1.12 | `GpuHostManifestReceipt` | Capability matrix that P2.7 fps/width/height honours |

**Downstream consumers:**

| Target | Surface | Role |
|---|---|---|
| P2.8 | `OneVideoPublicationComposer` | Mux rendered shots + Telugu TTS + subtitles |
| P2.9 | Legal/consent gate | Sign provenance over rendered bytes |
| P2.10 | T01 end-to-end | First watchable video |

---

## §5 Honest Deferrals (Vow-12)

1. **Real GPU rendering is NOT charter-asserted.** The Vow-11 slice
   filter (`FullyQualifiedName!~Live`) excludes the live driver
   from charter runs. The live half is wired and runnable on a
   Blender-equipped box via `RUN_REAL_BLENDER=1`.
2. **Render output pixel-bytes are NOT verified.** The signed
   manifest pins `ArgvCanonical` hashes (Blake2b-256 prefix) per
   shot, guaranteeing the spawn command is byte-stable. The
   rendered MP4 bytes are deterministic per Blender's own
   guarantees + GPU driver — not asserted by P2.7.
3. **`tools/render/render_shot.py` is a MINIMAL bpy script.** It
   ships a motif-colored world, a placeholder cube actor at world
   origin, one sun light, and a static camera with a camera-move-
   dependent distance offset. Full Cycles/EEVEE-Next material
   graphs, real rig load, materials, and HDRI environments are
   Phase 4+ refinement.
4. **No camera physical-intrinsics derivation in P2.7.** Camera
   uses a default 35mm focal heuristic from the camera-move token.
   Per-shot lens/aperture tuning is deferred.
5. **No audio at this stage.** Telugu TTS + ffmpeg trim/pad +
   subtitle muxing are P2.8 composer scope. P2.7 renders silent
   video; the composer adds audio.
6. **No materials beyond the motif-colored background.** Actor
   meshes carry default material. Visual quality refinement is
   Phase 4.
7. **No facial morphs / blendshapes / lipsync.** Lipsync animator
   is P2.7+ wiring inside the composer or a dedicated sub-item.
8. **JobId is not part of the contract.** A runtime caller MAY
   xor `JobId` into the seed at the call boundary, but the
   charter contract is keyed on `(storyId, shotIndex)` only.

---

## §6 Triggers

- **Proceed:** `brother proceed p2.7 real render live` (FIRED 2026-05-18)
- **Lock:**    `brother lock p2.7 real render live`
- **Parent (Phase 2 sealed):** `brother lock phase 2 cinema first done`

**Charter discipline:** No `--force`, no `--no-verify`, no auto-advance.
T02 baseline-43 closure: dispatch-math side closes here; full live-pixel
closure happens on the Blender-equipped box validation pass.
