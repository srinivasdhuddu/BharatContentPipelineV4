# T01_FIRST_OUTPUT_RUNBOOK — P2.10

**Ns:** `cinema.phase2.t01-first-output`
**Live Ns:** `cinema.phase2.t01-first-output.live`
**Schema:** `cinema.t01-first-output.manifest.v1`
**Owner:** Bharat Content Pipeline V3

P2.10 closes the FIRST end-to-end output surface of Phase 2 — the
T01 News reel generated as one signed orchestration plan that fuses
P2.7 + P2.8 + P2.9 into a single ordered execution:

```
  step 1     gate         ← P2.9 LegalPublishGateMatrix
  step 2..6  shot-01..05  ← P2.7 BlenderShotDispatchMatrix
  step 7     mux          ← P2.8 StoryOutputBundleMatrix
```

T01 is TierA, 5 shots, narrator-cast (see
`StoryboardShotMatrix.Row("T01", TierA, 5, 5, ...)`).

---

## §1 Charter half (Vow-11 eligible)

`T01FirstOutputMatrix.Plan()` returns a deterministic
`T01FirstOutputPlan`. Every field is content-hash backed:

| Field | Source | Hash |
|---|---|---|
| `GatePrecheckHashHex` | P2.9 `LegalPublishGateMatrix.Plan("T01")` | first 16 hex of Blake2b-256 |
| `PerShotDispatchHashHex` | P2.7 `BlenderShotDispatchMatrix.PlanAll("T01")` (5 plans, Ordinal sorted by ShotIndex) | first 16 hex of Blake2b-256 |
| `BundlePlanHashHex` | P2.8 `StoryOutputBundleMatrix.Plan("T01")` | first 16 hex of Blake2b-256 |

Signed receipt schema: `cinema.t01-first-output.manifest.v1`.
Verify uses manual `BigInteger.Parse("0"+sigHex)` + `ModPow`
(mirrors P2.8 / P2.9 pattern). Test charter triple
`D=2753, E=17, N=3233`.

---

## §2 Live half (env-gated)

`SharedLibrary/FirstOutput/Live/T01FirstOutputRunner.cs` —
namespace contains `Live`, so it is **excluded from Vow-11
charter**. Tests under `IntegrationTests.FirstOutput.Live` skip
silently when the env guard is not set.

### Env contract

```
RUN_REAL_T01=1
BCP_BLENDER_EXE=<absolute path to Blender 5.1 binary>
BCP_FFMPEG_EXE=<absolute path to ffmpeg binary>
```

### Execution

```csharp
var result = T01FirstOutputRunner.Invoke(
    blenderExeAbsPath: Environment.GetEnvironmentVariable("BCP_BLENDER_EXE")!,
    ffmpegExeAbsPath:  Environment.GetEnvironmentVariable("BCP_FFMPEG_EXE")!,
    repoRootAbsPath:   RepoRoot(),
    perStepTimeout:    TimeSpan.FromMinutes(10));
```

Walks gate → 5 shots → mux. First failure halts.

---

## §3 Per-step exit criteria

| Step | Pass condition |
|---|---|
| gate | `GatePublishAllowed == true` (P2.9 → PASS) |
| shot-01..05 | exit 0 AND `OutputRelPath` exists AND bytes > 0 |
| mux | exit 0 AND `final.mp4` exists AND bytes > 0 |

Any failure → orchestration halts, `Success=false`, reason-traced.

---

## §4 Smoke probes

- Charter slice:
  `dotnet test tests/IntegrationTests/IntegrationTests.csproj --filter "FullyQualifiedName~FirstOutput&FullyQualifiedName!~Live"`
- Live smoke (Blender-equipped box):
  `RUN_REAL_T01=1 BCP_BLENDER_EXE=... BCP_FFMPEG_EXE=... dotnet test --filter "FullyQualifiedName~FirstOutput.Live"`

---

## §5 Wiring

**Upstream (consumed by P2.10):**

| Source | Surface |
|---|---|
| P2.7 `BlenderShotDispatchMatrix` | 5 per-shot dispatch plans for T01 |
| P2.8 `StoryOutputBundleMatrix` | T01 bundle plan + concat-list + final.mp4 path |
| P2.9 `LegalPublishGateMatrix` | T01 PASS/BLOCK decision |

**Downstream (will consume P2.10 receipts):**

| Sink | Surface |
|---|---|
| P2.11 all-13-done | uses same orchestration template for T02..T13 |
| P2.12 phase-2-sealed | acceptance manifest carries the T01 first-output receipt |

---

## §6 Honest Deferrals (Vow-12)

1. **Final-output bytes-hash NOT charter-pinned.** First live run
   on Blender-equipped box ESTABLISHES the canonical hash; a
   future sub-item can promote that hash into the manifest.
   Matches the P2.7 #1 deferral.
2. **No per-shot retry.** First shot failure halts orchestration.
   Retry policy = future sub-item.
3. **No parallel rendering.** 5 shots run serially. Parallelism
   = future sub-item (host caps already pinned by P1.12).
4. **No GPU scheduling.** Blender chooses the device per its
   own preferences; no fairness check.
5. **No live legal revocation channel** (carries P2.9 #2).
6. **No pixel diff against reference frames.** Render output is
   trusted; visual QA = Phase 4 review.
7. **No audio mux.** P2.4 voice budget is reflected in shot
   duration; actual audio binding is Phase 4+.
8. **HTTP env-flake band still escapes LiveService filter** —
   same disclosure as P2.7/P2.8/P2.9; not a P2.10 regression.

---

## §7 Triggers

- **Proceed:** `brother proceed p2.10 t01 first done` (FIRED 2026-05-18)
- **Lock:**    `brother lock p2.10 t01 first done`
- **Parent (Phase 2 sealed):** `brother lock phase 2 cinema first done`

**Charter discipline:** No `--force`, no `--no-verify`, no auto-advance.
