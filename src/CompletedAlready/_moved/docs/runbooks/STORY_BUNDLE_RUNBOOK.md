# STORY_BUNDLE_RUNBOOK — P2.8

**Ns:** `cinema.phase2.story-bundle`
**Schema:** `cinema.story-bundle.manifest.v1`
**Owner:** Bharat Content Pipeline V3

P2.8 closes the per-story output composer surface — for each of the
13 canonical stories (T01..T13), `StoryOutputBundleMatrix` fuses ALL
six upstream Phase-2 contracts into one deterministic bundle plan +
signed manifest receipt:

| Upstream | Source | Hash field |
|---|---|---|
| P2.1 | `TierRenderBudgetMatrix` | `BudgetContractHashHex` |
| P2.3 | `StoryboardShotMatrix` | `StoryboardContractHashHex` |
| P2.4 | `TeluguVoiceBeatBudgetMatrix` | `VoiceContractHashHex` |
| P2.5 | `StoryMotifBindingMatrix` | `MotifContractHashHex` |
| P2.6 | `StorySceneRigBindingMatrix` | `RigContractHashHex` |
| P2.7 | `BlenderShotDispatchMatrix` | `DispatchContractHashHex` |

Each upstream hash = first 16 hex chars of Blake2b-256 over the
canonical content string. Same `storyId` → byte-identical bundle.

---

## §1 ffmpeg concat-demuxer argv canonical

For every story, the bundle plan derives the canonical concat-demuxer
argv (tokens joined with `|`):

```
ffmpeg|-y|-f|concat|-safe|0|-i|outputs/{StoryId}/concat.txt|-c|copy|outputs/{StoryId}/final.mp4
```

The concat-list file content is deterministic LF-terminated UTF-8
(no BOM), one `file '...'` line per shot in `shotIndex` order:

```
file 'renders/{StoryId}/shot_00.mp4'
file 'renders/{StoryId}/shot_01.mp4'
...
```

### Per-story bundle totals (mirrors P2.7)

| Story | Tier | Shots | Per-shot frames | Total frames | Total sec | Tolerance |
|---|---|---|---|---|---|---|
| T01 | A | 5  | 180 | 900  | 30.0 | ±2.0 |
| T02 | A | 5  | 180 | 900  | 30.0 | ±2.0 |
| T03 | A | 5  | 180 | 900  | 30.0 | ±2.0 |
| T04 | B | 8  | 225 | 1800 | 60.0 | ±3.0 |
| T05 | B | 10 | 270 | 2700 | 90.0 | ±4.0 |
| T06 | B | 8  | 225 | 1800 | 60.0 | ±3.0 |
| T07 | C | 5  | 180 | 900  | 30.0 | ±4.0 |
| T08 | C | 5  | 180 | 900  | 30.0 | ±4.0 |
| T09 | C | 5  | 180 | 900  | 30.0 | ±4.0 |
| T10 | C | 5  | 180 | 900  | 30.0 | ±4.0 |
| T11 | C | 5  | 180 | 900  | 30.0 | ±4.0 |
| T12 | C | 5  | 180 | 900  | 30.0 | ±4.0 |
| T13 | C | 5  | 180 | 900  | 30.0 | ±4.0 |
| **Total** | — | **76** | — | **15300** | **510.0** | — |

---

## §2 Operator workflow

### Offline (charter-only, Vow-11 surface)
1. `StoryOutputBundleMatrix.PlanAll()` returns 13 plans.
2. `StoryOutputBundleManifestReceiptSigner.Sign(...)` signs each.
3. Verify via `Verify(receipt, e, n)`.

### Live (env-gated, not asserted by Vow-11)
On a `ffmpeg`-equipped box, after P2.7 real renders exist at
`renders/{StoryId}/shot_{ii}.mp4`:

```powershell
$env:RUN_REAL_MUX = "1"
$env:BCP_FFMPEG_EXE = "C:\Program Files\FFmpeg\bin\ffmpeg.exe"
dotnet test --filter "FullyQualifiedName~FfmpegConcatMuxDriver"
```

`FfmpegConcatMuxDriver.Invoke(plan, exe, repoRoot, timeout)` writes
the concat list, spawns ffmpeg, captures stdout/stderr tails (2KiB
each), and verifies the final `outputs/{StoryId}/final.mp4` exists.

---

## §3 Smoke probes

- `dotnet test tests/IntegrationTests/IntegrationTests.csproj --filter "FullyQualifiedName~StoryBundle&FullyQualifiedName!~Live"` — pure plan/contract assertions.
- Live smoke: see §2 with `RUN_REAL_MUX=1`.

---

## §4 Wiring

**Upstream (consumed by P2.8):**

| Source | Surface |
|---|---|
| P2.1 `TierRenderBudgetMatrix` | per-story target + tolerance |
| P2.3 `StoryboardShotMatrix` | shot count + cast + cameras |
| P2.4 `TeluguVoiceBeatBudgetMatrix` | per-beat target duration |
| P2.5 `StoryMotifBindingMatrix` | per-shot motif id |
| P2.6 `StorySceneRigBindingMatrix` | per-shot actor + pose |
| P2.7 `BlenderShotDispatchMatrix` | per-shot dispatch plan + paths |

**Downstream (will consume P2.8 manifests):**

| Sink | Surface |
|---|---|
| P2.9 `LegalConsentManifest` | gates publish on consent receipt |
| P2.10 T01-first-done | first watchable T01 final.mp4 |
| P2.11 all-13-done | full 13-output run |
| P2.12 phase-2-sealed | signed acceptance manifest |

---

## §5 Honest Deferrals (Vow-12)

1. **Real ffmpeg execution is NOT charter-asserted.** The Vow-11
   slice excludes `Live` namespaces. P2.8 charter only pins the
   plan + manifest + argv canonical — bytes are validated on the
   ffmpeg-equipped box.
2. **Audio mux is NOT P2.8 surface.** Final MP4s ship silent. Telugu
   TTS stitching against P2.4 voice-beat plan = P2.10+ when real
   per-shot renders exist.
3. **Subtitles / captions NOT in P2.8.** Phase 4+.
4. **Legal/consent gate NOT in P2.8.** That is the dedicated P2.9
   surface; P2.8 plans do NOT carry a `LegalConsentClearedHash`.
5. **Pixel-byte determinism NOT asserted** — ffmpeg `-c copy` is a
   bit-exact stream-copy mux, but the upstream MP4 bytes (P2.7 live
   renders) are themselves driver-dependent.
6. **PlanAll alignment guard is matrix-only.** If a future upstream
   matrix changes shot counts, the alignment guard trips before any
   ffmpeg call.
7. **Concat-demuxer requires identical codec/timebase across input
   shots.** P2.7 pins H.264/MPEG4 30 fps 1920×1080 for every shot —
   honoured by `render_shot.py`. A future heterogeneous-input regime
   would require `-c copy` → `concat filter` + re-encode (out of scope).
8. **No `JobId` in the contract.** Bundle is keyed on `storyId` only,
   matching P2.7's `(storyId, shotIndex)` contract.
9. **HTTP-integration env-flake band (PipelineApiTests etc.) still
   escapes the LiveService filter** — same disclosure as P2.7 §5 #9;
   not a P2.8 regression.

---

## §6 Triggers

- **Proceed:** `brother proceed p2.8 composer wired` (FIRED 2026-05-18)
- **Lock:**    `brother lock p2.8 composer wired`
- **Parent (Phase 2 sealed):** `brother lock phase 2 cinema first done`

**Charter discipline:** No `--force`, no `--no-verify`, no auto-advance.
