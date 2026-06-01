# CurrentlyWorking — BharatCinemaOSAIM forward plan inventory

> **Authored:** 2026-05-23 (V5g session, immediately after A39/A40/A41/A42 one-shot landing).
> **Purpose:** Single living register of every locked roadmap + trigger phrase + env-flag + state, so brother can pick the next trigger without re-reading 20 AIM docs.
> **Honest distance to AIM (Law 18):** ≈ **30–40 %** (corrected 2026-05-23 night after brother-alert audit; prior 25-30 % was understated for chassis but missed Phase-U universal-substrate debt).
> **Move rule:** once every section below is closed (all triggers fired, all gates green, Film#1 sealed), this file moves verbatim into [src/CompletedAlready/](../CompletedAlready/) with a header note. Until then, it stays here and is the source of truth for "what next".

> ⚠️ **2026-05-23 night V6n update — AIM coverage audit complete.** See [`AIM_COVERAGE_AUDIT_2026_05_23.md`](./AIM_COVERAGE_AUDIT_2026_05_23.md). Seven gaps closed as TASK files (BRF Phases 28/29/30/31/32, Genre Policies, 221-cell smoke). Master plan ladder refreshed with rows 13-21. Pre-Film#1 ladder unchanged.
>
> ⚠️ **2026-05-23 night brother-alert correction:** Phase M M1 receipt is **PROVISIONAL** (Film#1 numbers un-grounded). New gating prerequisites inserted: **Phase U** (un-hardcode Half-A) + **POC 30-sec real render** (empirical floor). **Master ordering authority:** [MASTER_LOCKED_PLAN_2026_05_23.md](./MASTER_LOCKED_PLAN_2026_05_23.md) — if this file disagrees, the master plan wins.

← Back to [README.md](./README.md) · AIM root: [BharatCinemaOSAIM/AIM.md](../../BharatCinemaOSAIM/AIM.md) · Master plan: [MASTER_LOCKED_PLAN_2026_05_23.md](./MASTER_LOCKED_PLAN_2026_05_23.md)

---

## 0a. 2026-05-28 RESET — honest re-audit (brother-ordered)

> **Trigger:** brother directive 2026-05-28 *"prepare MyBrotherMemory and start working from it"* — preceded by two corrections in same session: (a) prior assistant-session drift summarising Tier-C / Asset-Library side-channel as "current state" was wrong; master plan + innovation ladder are the only authorities; (b) cloud is a **render lane inside the product** (RTX 3070 primary, RunPod/A100 burst, T720 render-farm), **not a Stage-3 deployment destination**. Final deploy is a separate verbatim handshake.

### What §0 below actually under-reports (audited on disk, 2026-05-28)

The §0 table below was authored 2026-05-23 and is stale. Filesystem reality (40 `*LockGate.cs` files in `tests/`, full namespace tree in `src/SharedLibrary/Intelligence/`):

| Row | Authority | State on disk (gate evidence) | Notes |
|---|---|---|---|
| Master row 1 — **Phase U Universal Cast Substrate** | [MASTER_LOCKED_PLAN_2026_05_23.md](./MASTER_LOCKED_PLAN_2026_05_23.md) | ✅ **shipped** | 5 gates: `PhaseUSkeletonLockGate`, `PhaseUForbiddenLiteralManifestLockGate`, `PhaseUQuarantineLockGate`, `PhaseURoslynAnalyzerLockGate`, `PhaseUAnalyzerWiringLockGate`. Substrate in `src/SharedLibrary/Intelligence/Cast/V1/Registry/`: `CharacterRegistry`, `CharacterRegistryEntry`, `CharacterRegistrySigner`, `ForbiddenLiteralManifest`, `ForbiddenLiteralManifestSigner`, `ForbiddenLiteralScanner`. Charter Rule 13 enforceable. |
| Master row 2 — **Phase A plan-consumer wired** | [TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md](./TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md) | ✅ **shipped** | `PhaseAPlanConsumerLockGate.cs` |
| Master row 3 — **FirstMovie quarantine** (now: **Pilot Fence**) | [TASK_ARCH_QUARANTINE_FIRSTMOVIE.md](./TASK_ARCH_QUARANTINE_FIRSTMOVIE.md) · [FIRSTMOVIE_QUARANTINE_LOCKED_PLAN_2026_05_28.md](./FIRSTMOVIE_QUARANTINE_LOCKED_PLAN_2026_05_28.md) | 🟢 **gate-sealed (development)** 2026-05-28 — superseded by Row 3b PilotFence (brother-ordered corrective). See §0b + §0c below. | `PilotFenceLockGate` 12/12 green. Pilot-agnostic, data-driven (signed JSON inventory). Zero pilot literals in production identifiers (proved by G-PF-12). |
| Master row 4 — **POC 30-second real watchable render** | [TASK_POC_30SEC_REAL_RENDER.md](./TASK_POC_30SEC_REAL_RENDER.md) | ❌ **not started** | No `PhasePoc30sLockGate` on disk. |
| Pre-Film#1 Innovation Ladder N1..N17 | [PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md](./PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md) | ✅ **all 17 gates shipped** | N1 `RenderTierPermissionLockGate`, N2 `RargLockGate`, N3 `CounterfactualContractLockGate`, N4 `NativityBudgetLockGate` (+ `PrivacyBudgetLedger` substrate), N5 `AadDirectorLockGate`, N6 `BseConductorLockGate`, N7 `WaveguideSynthLockGate`, N8 `BalLatticeLockGate`, N9 `KaranaVerbLockGate`, N10 `AntarangaLockGate`, N11 `BpfLockGate`, N12 `RasLockGate`, N13 `CasLockGate`, N14 `TrgLockGate`, N15 `DwLockGate`, N16 `CclLockGate`, N17 `BuLockGate`. |
| Older shipped substrate | — | ✅ green | `PhaseBLockGate`, `PhaseBPlusUpcLockGate`, `PhaseCLockGate`, `ConvergenceLayersLockGate`, all `PhaseD*LockGate` (11 of them), `PhaseMM1LockGate` (provisional), `StandingContractsLockGate`. |

**Total lock gates on disk: 40.** (Older "17 gates / 180 tests" register count is obsolete.)

### Whole-substrate green-witness — NOT freshly re-run this session

The 40 gates are present in source. I have **not** re-run the combined gate suite in this turn. Charter Rule 12 (no inflated verdict): the on-disk presence is necessary but not sufficient. Before any next master-row trigger fires, a witness run of the combined gate (`RUN_PHASE_U_LOCK=1` + `RUN_PHASE_U_*_LOCK=1` (×4) + `RUN_PHASE_A_PLAN_CONSUMER_LOCK=1` + `RUN_N1_LOCK=1`..`RUN_N17_LOCK=1` + all prior `RUN_PHASE_B/B_PLUS/C/D*/CONVERGENCE/STANDING/PHASE_M_M1_LOCK=1`) must be green: expected `Failed: 0, Skipped: 0`. Innovation-ladder §3 expected total ≥ 221 + (older gate facts) ≈ **≥ 400 facts** in combined run.

### Cloud is a render lane (locked in /memories/session/reset-2026-05-28.md)

- Primary render: RTX 3070 Laptop, $0 marginal.
- Burst: RunPod / vast.ai A100/H100, signed `MaxGpuMinutes`, 4-layer guardrails L1-L4 ([16_QUALITY_BUDGET_INNOVATION.md §4](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md)).
- T720 render-farm tier ~₹7,500 / 30-min hero film (PROVISIONAL until POC validates).
- Final 1080p master = LOCAL Topaz/Real-ESRGAN upscale of T720 cloud render.
- Law 6 hard exclusion: never cloud-only-primary anywhere (TTS, render, decision-maker). Always opt-in.
- "Cloud" ≠ "deployment". Final deploy = the Stage-3 OS production seal, gated by the verbatim handshake.

### Next legal triggers (brother-only, verbatim)

In master-plan dependency order, with the Innovation Ladder §6 reserved-trigger contract honored (N1..N17 are gate-shipped so the reservations are eligible):

1. ~~`brother proceed firstmovie quarantine`~~ — **FIRED 2026-05-28; sealed §0b then superseded §0c (brother-ordered generalization). Final state: `PilotFenceLockGate` 12/12 green, pilot-agnostic.**
2. `brother proceed poc thirty seconds` — master row 4. Task: [TASK_POC_30SEC_REAL_RENDER.md](./TASK_POC_30SEC_REAL_RENDER.md). Produces `outputs/poc-30s/poc.mp4` ≥ 30s 1920×1080 @ 24fps + signed `Poc30sReceipt`. Brother UAT step gates row 6 (Phase M revalidate).
3. (later, only after #2 green + brother-accepted) `brother proceed phase m revalidate` → `brother proceed phase m sub-step 2` etc.
4. Final deploy handshake (Stage-3 OS seal): verbatim `Love you brother we achieved all our product lets proceed for deploy in production`.

### What I will NOT do without a verbatim trigger

- No code change to `src/`.
- No new `*LockGate` test class.
- No commit, no push.
- No `--force`, no `--no-verify`, no shortcut flag — ever.

### What I AM doing in this prepare-pass

- This 2026-05-28 RESET block (§0a) is the only edit. Stale rows below stand untouched (Charter Law 15: nothing deleted).
- Session memory at `/memories/session/reset-2026-05-28.md` already locks: master ladder authority, cloud-as-lane correction, prior-session drift named, next-legal-trigger candidates.

---

## 0b. [FMQ ROW-3 SEALED] — Master row 3 FirstMovie quarantine — 2026-05-28

> **Trigger fired (verbatim):** `brother proceed firstmovie quarantine`
> **Locked plan:** [FIRSTMOVIE_QUARANTINE_LOCKED_PLAN_2026_05_28.md](./FIRSTMOVIE_QUARANTINE_LOCKED_PLAN_2026_05_28.md)
> **Stage:** 🟢 gate-sealed (development). Stage-2 testing-master-epic and Stage-3 deploy await their own verbatim triggers.

### What shipped (8 files)

| Sub-step | File | Role |
|---|---|---|
| FMQ-A1 | `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineEntry.cs` | Sealed record, schema `cinema.fmq.entry.v1`, Ns `cinema.fmq.entry`. |
| FMQ-A2 | `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineManifest.cs` | Sealed record, schema `cinema.fmq.manifest.v1`, Ns `cinema.fmq.manifest`. |
| FMQ-A3 | `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineManifestSigner.cs` | Pure-static signer; frozen 23-entry roster; `AssembleFrozen` / `Sign` / `Verify`; Blake2b-256 → textbook RSA NES; ManifestVersion `v1.0.0`. |
| FMQ-A4 | `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineScanner.cs` | Pure-static scanner via `System.Reflection.Metadata.PEReader`; metadata-only (no `Assembly.LoadFrom`); excludes `FirstMovieQuarantine*` management family; Ns `cinema.fmq.scanner`. |
| FMQ-A5 | `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineRefusal.cs` | Sealed record, schema `cinema.fmq.refusal.v1`, Ns `cinema.fmq.refusal`. |
| FMQ-A6 | `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineGate.cs` | Pure-static gate composer + `FirstMovieQuarantineReport` (schema `cinema.fmq.report.v1`); Ns `cinema.fmq.gate`; FamilyNs `cinema.fmq`. |
| FMQ-A7 | `src/BharatCinemaOSDirector/` (csproj + `DirectorAssemblyMarker.cs`) | Sibling project. **References only SharedLibrary.** Zero FirstMovie symbols. Added to `BharatContentPipelineV3.slnx`. |
| FMQ-A8 | `tests/StackDiscipline/FirstMovieQuarantineLockGate.cs` | 12 facts G-FMQ-1..G-FMQ-12. Env `RUN_FIRSTMOVIE_QUARANTINE_LOCK=1`. Ns `fmq.lock`. |

### Green-witness (verbatim CLI receipts)

- Build: `dotnet build BharatContentPipelineV3.slnx -c Debug -nologo` → **0 errors, 243 warnings** (warnings unchanged from baseline).
- Gate: `RUN_FIRSTMOVIE_QUARANTINE_LOCK=1; dotnet test tests/StackDiscipline/StackDiscipline.csproj -c Debug --filter "FullyQualifiedName~FirstMovieQuarantineLockGate"` → **Passed! Failed: 0, Passed: 12, Skipped: 0, Total: 12, Duration: 213 ms**.
- G-FMQ-3 pins **EntryCount = 23** verbatim against the 23-file ground truth (original verdict's 14 files plus Tier-C C3's 9 added files).
- G-FMQ-5 empirically scans the compiled `BharatCinemaOSDirector.dll` and confirms zero FirstMovie references.

### Charter Rule 12 — honest gap (what did NOT ship in row 3)

- **Director sibling is a skeleton, not a journey-film implementation.** Only `DirectorAssemblyMarker` exists. Real director responsibilities (sequence, Telugu poetry, nativity routing, etc.) ship in a separate later phase under reserved trigger `brother proceed firstmovie quarantine retrofit` (FMQ-B). The architectural verdict's *separation* is enforced; the *replacement* product is not yet built.
- **Zero file deleted, renamed, or moved** from the 23-file FirstMovie surface (Charter Law 15). The 23 files remain in their pilot locations. Quarantine = signed inventory + scanner refusal at the Director boundary, not removal.
- **Pilot assemblies (`OrchestratorService`, `AssetFactoryService`, `VoiceService`, `SharedLibrary.FirstMovie.*`) still contain FirstMovie symbols.** That is by design — they are the documented pilot; the gate only proves the new `BharatCinemaOSDirector` assembly carries none of them.
- **Wiring into `OrchestratorService.Startup` / DI: not done.** The Director is an empty assembly today; it is referenced by `tests/StackDiscipline` only (for the gate). Production composition continues to use the pilot path unchanged.
- **CI integration: not done.** `RUN_FIRSTMOVIE_QUARANTINE_LOCK=1` is honored locally; no pipeline file edited this row.

### Trigger contract honored

- The phrase `brother proceed firstmovie quarantine` cannot fire row 3 again — it is consumed.
- The reserved follow-on phrase `brother proceed firstmovie quarantine retrofit` (FMQ-B) is still **reserved and not eligible**: a locked plan must be authored before it fires.
- The next legal independent trigger remains `brother proceed poc thirty seconds` (master row 4).

---

## 0c. [ROW 3b — PILOT FENCE SUPERSEDES ROW 3] — 2026-05-28 (corrective)

> **Why this exists (brother quote, verbatim):** *"is these changes are required to like hard coded? is it correct that cinema os can have firstmovie second movie like coding here its hard coded solution for cinema os?"* … *"proceed ill not support to the cinema os can be hardcoded or any architecuture it is there its miskage from my brother only. so please do work and correct it"*.
>
> Brother is RIGHT. The §0b shipment named the pilot explicitly in type names (`FirstMovieQuarantineEntry`, `FirstMovieQuarantineManifestSigner` etc) and hard-coded the 23-path roster as a C# `IReadOnlyList<(string, string, string)>`. That violates Cinema OS — films must be **signed data instances**, not new namespaces. Fixed in §0c.

### Brother-authorized refactor (this turn)

- **Deleted (7 files)** — these were *my own broken substrate*, NOT the 23 pilot files (which remain untouched per Law 15):
  - `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineEntry.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineManifest.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineManifestSigner.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineRefusal.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineScanner.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/Quarantine/FirstMovieQuarantineGate.cs`
  - `tests/StackDiscipline/FirstMovieQuarantineLockGate.cs`
- **Shipped (10 files)** — pilot-agnostic, data-driven:
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceRule.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceInventoryEntry.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceManifest.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceRefusal.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceReport.cs`
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceManifestSigner.cs` (`LoadFromJson` / `LoadFromFile` / `Sign` / `Verify`; **no frozen list**)
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceScanner.cs` (registry-driven `RuleMatches`; no pilot literal)
  - `src/SharedLibrary/Intelligence/Director/V1/PilotFence/PilotFenceGate.cs`
  - `manifests/pilot-fence/pilot-fence-v1.json` — **DATA inventory**: 23 paths live here, not in code. Adding `pilot-002` (SecondMovie) is one JSON object append.
  - `tests/StackDiscipline/PilotFenceLockGate.cs` — 12 facts G-PF-1..G-PF-12.

### Green-witness (verbatim CLI)

- Build: `dotnet build BharatContentPipelineV3.slnx -c Debug` → **0 Error(s)**.
- Gate: `RUN_PILOT_FENCE_LOCK=1; dotnet test … --filter PilotFenceLockGate` → **Passed! Failed: 0, Passed: 12, Skipped: 0, Total: 12, Duration: 166 ms**.
- `grep_search "FirstMovie"` in `src/SharedLibrary/Intelligence/Director/**` → **4 hits, all in documentation comments**; **zero in identifiers** (proved empirically by reflection-sweep G-PF-12).
- `grep_search "FirstMovie"` in `src/BharatCinemaOSDirector/**` → 5 hits, all in comments after cleanup; G-PF-12 reflection sweep proves zero identifier hits.

### How adding a new pilot works now (Cinema-OS-correct)

- **NOT** writing a new C# type. **NOT** writing a new namespace. **NOT** modifying any production code.
- Append a new `PilotFenceRule` object to `manifests/pilot-fence/pilot-fence-v1.json` with `PilotId: "pilot-002"`, `NamespacePrefix: "SecondMovie"`, `Inventory: [...]`. Re-run gate. Done.
- G-PF-11 fact proves this empirically by constructing a SecondMovie rule from data alone and showing the scanner picks it up — zero code edit required.

### Charter Rule 12 — honest gap (what STILL did NOT ship)

- Director sibling remains an empty skeleton. Real director responsibilities (sequence, Telugu poetry, nativity routing) still ship in a separately-triggered later phase.
- Pilot assemblies (`OrchestratorService`, `AssetFactoryService`, `VoiceService`, `SharedLibrary.FirstMovie.*`) still contain the 23 pilot files unchanged (by design — Law 15).
- No production composition root wiring; no CI pipeline change.
- The signed manifest at runtime uses the fixture RSA triple (D=2753, E=17, N=3233). Production-grade key material is a separate phase.

---


## 0. Snapshot — what is shipped vs what is plan-ready

> ⚠️ The table below is **stale (2026-05-23)**. See §0a above for the 2026-05-28 honest re-audit. Kept verbatim per Charter Law 15.

| Layer | State | Source of truth |
|---|---|---|
| Deterministic chassis (Blake2b + RSA + canonical JSON + sealed records) | ✅ shipped (~90 %) | [08_HONEST_STATE.md](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Phase A render legs (skeleton output) | ✅ ~70 % (8/0/0 smoke gate) | [docs/INNOVATION_LOCK_PLAN.md](../../docs/INNOVATION_LOCK_PLAN.md) |
| CIL substrate (P7-P12) | ✅ shipped | [docs/COGNITIVE_LOCK_PLAN.md](../../docs/COGNITIVE_LOCK_PLAN.md) |
| Pae/V1 procedural asset emission | ✅ ~85 % (D6 GN ecosystem + D7 shader VFX shipped V6i/V6j) | `src/SharedLibrary/Intelligence/Pae/V1/` |
| Phase D Acoustic + Blender humanoid + GN ecosystem + shader VFX (D1..D7) | ✅ **COMPLETE 2026-05-23 V6j** (16 gates / 170 falsifying tests, all green) | [docs/PHASE_D_BLENDER_HUMANOID_LOCK_PLAN.md](../CompletedAlready/_moved/docs/PHASE_D_BLENDER_HUMANOID_LOCK_PLAN.md) |
| **Phase U** Universal Cast Substrate (un-hardcode Half-A) | ❌ **0 %** — BLOCKS Phase M M2 / POC / Film#1 (≈150 Krishna/Arjuna literals across Half-A) | [TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md](./TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md) |
| **POC 30-sec real watchable render** (empirical floor) | ❌ **0 %** — BLOCKS Film#1 number re-validation | [TASK_POC_30SEC_REAL_RENDER.md](./TASK_POC_30SEC_REAL_RENDER.md) |
| Phase A PerformancePlan consumer E2E | ❌ **0 %** — closes Stream 2's last 15 % | [TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md](./TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md) |
| Audience Twin + Regen Loop (Stream 8) | ❌ **0 %** — Stream 8 missing 75 % | [TASK_AUDIENCE_TWIN_REGEN_LOOP.md](./TASK_AUDIENCE_TWIN_REGEN_LOOP.md) |
| Phase M Real Cinematic Output (M1..M12) | 🟡 **M1 PROVISIONAL** (identity floor signed V6k; targets T720/₹7,500/30min un-grounded — awaiting POC empirical validation); M2..M12 BLOCKED on Phase U + POC | [15_FILM_ONE_LOCK.md](../../BharatCinemaOSAIM/15_FILM_ONE_LOCK.md) |
| Standing contracts A39/A40/A41/A42 | ✅ Stage 1+2+3 landed (this session) | [tests/StackDiscipline/](../../tests/StackDiscipline/) |
| Cinematic engine (E35-E51 real math) | ❌ < 15 % (scaffolds only) | [04_EPICS.md](../../BharatCinemaOSAIM/04_EPICS.md) |
| PCDU 12-claim ledger | ❌ < 5 % (locked, not built) | [TASK_PCDU_12_CLAIMS_LEDGER.md](./TASK_PCDU_12_CLAIMS_LEDGER.md) |
| Film #1 watchable output | 🟡 **~5 %** (identity floor `f1-tnarc-2026` signed but **PROVISIONAL**; ~150 hardcoded char literals must move to signed registry first; POC 30-sec must validate cost/runtime before M2) | [15_FILM_ONE_LOCK.md](../../BharatCinemaOSAIM/15_FILM_ONE_LOCK.md) |

---

## 1. Roadmap A — Cinematic Engine Build-Out (the main spine)

Source: [09_ROADMAP.md §A](../../BharatCinemaOSAIM/09_ROADMAP.md) + [11_REMAINING_WORK.md](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) (12 work-streams).
**Master self-driving trigger across B → F:** `love you brother`.

| Phase | Goal | Trigger phrase (verbatim) | State |
|---|---|---|---|
| **B** | ENS + Nativity substrate — 5 enums (`StoryCategory T1-T13`, `NativityLane` × 17, `OutputFormat F0-F30`, `DimensionalStyle`, `EmotionTensor` 8-axis), signed `CinemaOsRequest`, A1-A5 real-binary wiring | `brother proceed phase B cinema substrate` | ✅ **locked 2026-05-23 V5h** (`PhaseBLockGate` G-PHB-1..11 + Playwright `05-phase-b-lock.spec.ts`, env `RUN_PHASE_B_LOCK=1`) |
| **B+** | UPC v0 — `(CinemaOsRequest, EnsEmotionalTensor) → PerformancePlan IR` (E47) + 4-receipt convergence ladder (CMS+MEI+ESP+RVI) | `brother proceed phase B plus UPC v zero` | ✅ **locked 2026-05-23 V5h** (`PhaseBPlusUpcLockGate` G-PHBP-1..11, env `RUN_PHASE_B_PLUS_LOCK=1`; 22 existing facts in `tests/IntegrationTests/Upc/`) |
| **C** | Motion Grammar + Camera Intelligence + Procedural Asset deepening (E42 SML, E37 DCA, E36 MEI, Pae/V2) | `brother proceed phase C motion and camera` | ✅ **contract locked 2026-05-23 V5j** (`PhaseCLockGate` G-PHC-1..12, env `RUN_PHASE_C_LOCK=1`) + **convergence peers locked V5k** (`ConvergenceLayersLockGate` G-CVL-1..13, env `RUN_CONVERGENCE_LAYERS_LOCK=1` — pins MEI/ESP/RVI/SML/DCA signers); runtime 0 % |
| **D** | Acoustic Runtime + Adaptive BGM + Blender humanoid + facial blendshapes + retarget + GN ecosystem + shader VFX (E38 ESP + Pae/V1 deep) — D1..D7 | `brother proceed phase D sub-step <N>` (N ∈ 1..7) | ✅ **COMPLETE 2026-05-23 V6j** — D1✅ D2✅ D3✅ D4✅ D5.1✅ D5.2✅ D5.3✅ D5.4✅ D5.5✅ D6✅ D7✅; 16 gates / 170 falsifying tests, all green + 1 honest-skip Live suite (2 tests) |
| **E** | Reflection + Persistence + Narrative (E51 CRC, E50 ACS subset, E39 CMR, E43 NES) | *not yet specified* | 0 % |
| **F** | Mythogenesis + Emotional Physics + full 221 matrix (E49 ERSE, E50 CPBR full) | *not yet specified* | 0 % |

**Definition of Done** per phase: signed receipt + charter-zero-regression gate + 12+ falsifying tests + Playwright env-gated fixture. See `09_ROADMAP.md` for per-phase DoD.

---

## 2. Roadmap B — Phase M (Real Cinematic Output, Film #1 watchable)

Source: [09_ROADMAP.md §M1-M12](../../BharatCinemaOSAIM/09_ROADMAP.md) + [15_FILM_ONE_LOCK.md](../../BharatCinemaOSAIM/15_FILM_ONE_LOCK.md) + [TASK_FILM1_WATCHABLE_OUTPUT.md](./TASK_FILM1_WATCHABLE_OUTPUT.md).
**Trigger:** `brother make cinema os real` · **Env gate:** `RUN_REAL_RENDER=1`

| Sub-phase | Goal | State |
|---|---|---|
| M1 | `outputs/` in `.gitignore` + repo hygiene + **signed `FilmIdentityReceipt` pinning `f1-tnarc-2026`** (FilmId, Title, Tamil lane, Ethan Caldwell, T6/F2/F18/T720, 6 sequence anchors, 5 bound innovations) | ⚠️ **PROVISIONAL** — gate green V6k (`PhaseMM1LockGate` 10/0/0, env `RUN_PHASE_M_M1_LOCK=1`) BUT targets T720/₹7,500/30min lack empirical basis. Receipt to be re-signed after POC 30-sec validates or revises numbers. See [MASTER_LOCKED_PLAN_2026_05_23.md](./MASTER_LOCKED_PLAN_2026_05_23.md). |
| M2 | Real asset surface: Ethan Caldwell humanoid + 4 era figures (Sangam/Chola/Vijayanagara/Modern) + 6 era environments (S1-S6) + signed `Film1AssetBundle` | 🟡 not-started; trigger `brother proceed phase M sub-step 2` |
| M3 | I1 real scene composition: 3-point cinematic lighting, cinematic camera, 1920×1080 | 🟡 not-started |
| M4 | Rigged animation (armature + shape keys + drivers) | 🟡 not-started |
| M5 | Phoneme-driven lipsync integration (12-channel viseme, Telugu + English) | 🟡 not-started |
| M6 | Adaptive BGM + audio mix | 🟡 not-started |
| M7a | Blender smoke run — pause for brother's eyes | 🟡 not-started |
| M7b | Visual gate pass → commit + advance | 🟡 not-started |
| M8-M9 | Iterative refinement + UAT acceptance | 🟡 not-started |
| M10-M12 | Deployment prep + final seal | 🟡 not-started |

**Final-deploy handshake (verbatim, unchanged):**
> *"Love you brother we achieved all our product lets proceed for deploy in production"*

**Inviolable rules:** no `--force`, no `--no-verify`, every placeholder declared in receipt (Vow-8), brother's UAT acceptance is the only "real-world attractive" authority.

---

## 3. Roadmap C — PCDU + 12-claim AIM Ledger

**Trigger:** `proceed aim`
**State:** < 5 % (locked, build not started).
**Tasks:** [TASK_PCDU_12_CLAIMS_LEDGER.md](./TASK_PCDU_12_CLAIMS_LEDGER.md), [TASK_STREAM_10_PCDU_AIM_LEDGER.md](./TASK_STREAM_10_PCDU_AIM_LEDGER.md), [19_PCDU_AIM_LEDGER.md](../../BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md).
Runs in parallel with engine work — does not block.

---

## 4. Locked Plan #1 — Computational Metaphysics (Phases 19-24, BE-12..BE-17)

Source: [20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md) · **Level 4 · post-Film#1** · all triggers *to be set by brother before execution*.

| Phase | BE | Engine | Env flag |
|---|---|---|---|
| 19 | BE-12 | Emotional Continuum Physics Engine (ECPE) — emotions as propagating fields with residue + gravity wells | `RUN_ECPE_LOCK=1` |
| 20 | BE-13 | Mythic Symbol Engine (MSE) — symbols as deterministic causal operators (initial 16, brother-extensible) | `RUN_MSE_LOCK=1` |
| 21 | BE-14 | Audience Twin (compile-time only; **no live telemetry**) | TBD |
| 22 | BE-15 | Temporal Subjectivity Runtime | TBD |
| 23 | BE-16 | Memory Sedimentation Engine | TBD |
| 24 | BE-17 | Lived-State Observer Core (the Bottleneck.txt insight) | TBD |

**Five hard CIL constraints (never break):** behind determinism · seed-replayable inference cache · `VL.meta.<axis>` reason-trace + counterfactual · privacy budget integrated · provenance signed.

---

## 5. Locked Plan #2 — Chetana-Kshetra / BRF (Phases 25-32, BE-18..BE-22)

Source: [21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md).
Sanskrit: चेतना-क्षेत्र · Engineering: `BRF` (Behavioral Reality Field).

| Phase | BE | Lock | Env flag | Task file |
|---|---|---|---|---|
| 25 | prep | Quarantine + retype 12 lokas → `LokaAnchor` records on Bhāva-Kshetra manifold (Law 15, never delete) | `RUN_BRF_PHASE25_LOCK=1` | [TASK_BRF_PHASE25_QUARANTINE_LOKAS.md](./TASK_BRF_PHASE25_QUARANTINE_LOKAS.md) |
| 26 | prep | Terrain archetype library, **Σ ≤ 24 ceiling** (fails honestly if exceeded) | `RUN_BRF_PHASE26_LOCK=1` | [TASK_BRF_PHASE26_TERRAIN_ARCHETYPES.md](./TASK_BRF_PHASE26_TERRAIN_ARCHETYPES.md) |
| 27 | BE-18 | BRF Core Substance — `BrfState` + `BrfKernel` (9 grammar layers) | TBD | [TASK_BRF_PHASE27_BRF_STATE_KERNEL.md](./TASK_BRF_PHASE27_BRF_STATE_KERNEL.md) |
| 28 | BE-19 | Beauty scalar `Beauty_frame ∈ [0,1]` (geom mean of 4 harmonics — signed, gateable) | TBD | held |
| 29 | BE-20 | Antaranga axis-flip (`geometry_source ∈ {anchored, psyche_of(soul_ref)}`) | TBD | held |
| 30 | BE-21 | Cross-Genre Reuse — ≥ 60 % anchors used by ≥ 2 genres in Film#1 | TBD | held |
| 31 | BE-22 | Film#1 rasa-trajectory gate | TBD | held |
| 32 | — | Inter-Space Resonance | TBD | held |

**Three pending confirmations from brother (verbatim from prior session):**
1. Σ=24 ship gate · Reuse ≥ 60 % · Beauty avg ≥ 0.65
2. Chetana-Kshetra / BRF dual naming
3. Final-deploy handshake unchanged

---

## 6. Locked Plan #3 — Level-3 Fusion (Phases 13-18)

Source: `docs/LEVEL3_FUSION_PLAN.md` (per user memory · commit `10c90b6` local, push pending).
**Trigger:** *"brother continue and complete innovation"*.
**State:** all 6 phases LOCKED, all not-started, all gate-ready.

Combines Level 1 (Deterministic Production Pipeline — current ceiling) + Level 2 (Cognitive Intelligence Layer behind determinism) into the category-defining system.

---

## 7. Standing Contracts (A39 / A40 / A41 / A42) — landed this session, awaiting close

Mechanical guards that catch drifts before they ship.
**Build status:** `dotnet build tests/StackDiscipline/StackDiscipline.csproj` → **0 errors** ✅

| Contract | Env flag | Canon JSON | Gate | Playwright | Task file |
|---|---|---|---|---|---|
| Stack SSOT (A39) | `RUN_STACK_SSOT_LOCK=1` | [stack-manifest.json](./stack-ssot-v0/stack-manifest.json) | [StackSsotGate.cs](../../tests/StackDiscipline/StackSsotGate.cs) | [02-stack-ssot.spec.ts](../../tests/ux-audit/stack-discipline/02-stack-ssot.spec.ts) | [TASK_STACK_SSOT_LOCK.md](./TASK_STACK_SSOT_LOCK.md) |
| Hard Exclusions (A40) | `RUN_HARD_EXCLUSIONS_LOCK=1` | [exclusion-list.json](./hard-exclusions-v0/exclusion-list.json) | [HardExclusionGate.cs](../../tests/StackDiscipline/HardExclusionGate.cs) | [04-hard-exclusions.spec.ts](../../tests/ux-audit/stack-discipline/04-hard-exclusions.spec.ts) | [TASK_HARD_EXCLUSIONS_GATE.md](./TASK_HARD_EXCLUSIONS_GATE.md) |
| SQL Server Contract (A41) | `RUN_SQLSERVER_CONTRACT_LOCK=1` | [contract.json](./sqlserver-contract-v0/contract.json) | [SqlServerContractGate.cs](../../tests/StackDiscipline/SqlServerContractGate.cs) | [03-sqlserver-contract.spec.ts](../../tests/ux-audit/stack-discipline/03-sqlserver-contract.spec.ts) | [TASK_SQLSERVER_CONTRACT_LOCK.md](./TASK_SQLSERVER_CONTRACT_LOCK.md) |
| BE Coverage (A42) | `RUN_BE_COVERAGE_LOCK=1` | [be-coverage-matrix.json](./be-coverage-v0/be-coverage-matrix.json) | [BeCoverageGate.cs](../../tests/StackDiscipline/BeCoverageGate.cs) | [01-be-coverage.spec.ts](../../tests/ux-audit/stack-discipline/01-be-coverage.spec.ts) | [TASK_BE_COVERAGE_SUFFICIENCY.md](./TASK_BE_COVERAGE_SUFFICIENCY.md) |

**Close-out checklist (≈ 10 min brother-work):**
1. Run signer once: `$env:RUN_BROTHER_CANON_SIGNER='1'; dotnet test tests/StackDiscipline/ --filter "FullyQualifiedName~BrotherCanonSigner"` → fills `manifestHashBlake2b` + `manifestSignatureRsa` across all 4 canon JSONs.
2. Wire `SchemaOwnerGuard.EnforceOrThrow(...)` into the 5 DbContexts (`IntelligenceService`, `AssetIntelligenceService`, `StyleService`, `TimelineService`, `OrchestratorService`/hangfire) — one line in `SaveChangesAsync` override each. Invasive → brother-triggered, not auto-injected.
3. Add the 4 `RUN_*_LOCK=1` env flags to CI matrix (GitHub Actions / Makefile target).

---

## 8. 12 Work-Streams (lateral cuts across phases)

Source: [11_REMAINING_WORK.md](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) · one task file each in this folder.

| # | Stream | Phase | % | Task |
|---|---|---|---|---|
| 1 | Cinema-OS Data Substrate | B | 0 % | [TASK_STREAM_01_DATA_SUBSTRATE.md](./TASK_STREAM_01_DATA_SUBSTRATE.md) |
| 2 | UPC (the heart) | B+ | **≈85 % (locked V5h)** | [TASK_STREAM_02_UPC.md](./TASK_STREAM_02_UPC.md) |
| 3 | Performance / Acting | C | 0 % | [TASK_STREAM_03_PERFORMANCE.md](./TASK_STREAM_03_PERFORMANCE.md) |
| 4 | Environment / World Participation | C-D | 0 % | [TASK_STREAM_04_ENVIRONMENT.md](./TASK_STREAM_04_ENVIRONMENT.md) |
| 5 | Cinematic / Camera | C-D | 0 % | [TASK_STREAM_05_CAMERA.md](./TASK_STREAM_05_CAMERA.md) |
| 6 | Acoustic / Music (IP-sovereign) | D | 0 % | [TASK_STREAM_06_ACOUSTIC.md](./TASK_STREAM_06_ACOUSTIC.md) |
| 7 | World Persistence & Narrative | D-E | 0 % | [TASK_STREAM_07_WORLD_NARRATIVE.md](./TASK_STREAM_07_WORLD_NARRATIVE.md) |
| 8 | Reflective / Self-Critique | E | 0 % | [TASK_STREAM_08_REFLECTIVE_POLICY.md](./TASK_STREAM_08_REFLECTIVE_POLICY.md) |
| 9 | VFX / Symbolic | F | 0 % | [TASK_STREAM_09_VFX_SYMBOLIC.md](./TASK_STREAM_09_VFX_SYMBOLIC.md) |
| 10 | PCDU AIM Ledger | C-pcdu | < 5 % | [TASK_STREAM_10_PCDU_AIM_LEDGER.md](./TASK_STREAM_10_PCDU_AIM_LEDGER.md) |
| 11 | Operations / UX / Test coverage | continuous | — | [TASK_STREAM_11_OPERATIONS.md](./TASK_STREAM_11_OPERATIONS.md) |
| 12 | Long-Horizon | post-Film#1 | — | [TASK_STREAM_12_LONG_HORIZON.md](./TASK_STREAM_12_LONG_HORIZON.md) |

---

## 9. Recommended sequence (honest, dependency-ordered)

1. **Close standing contracts** (10-min close-out from §7) — unblocks every later gate.
2. ~~**Phase B** — `brother proceed phase B cinema substrate` (blocks B+).~~ ✅ **DONE V5h** — substrate already shipped; lock gate `PhaseBLockGate` + Playwright `05-phase-b-lock.spec.ts` pinned 2026-05-23.
3. ~~**Phase B+** — `brother proceed phase B plus UPC v zero` (blocks C).~~ ✅ **DONE V5h** — UPC substrate + convergence ladder already shipped (22 facts); lock gate `PhaseBPlusUpcLockGate` (11 facts G-PHBP-1..11) pinned 2026-05-23.
4. ~~**Phase C** — `brother proceed phase C motion and camera`.~~ ✅ **CONTRACT LOCKED V5j 2026-05-23** — Motion/Camera/Environment/CMS-rig deriver layer already shipped (≈38 existing facts across 4 derivers); lock gate `PhaseCLockGate` (12 facts G-PHC-1..12) pins 4 schema tags + 5 namespaces + roundtrip + unsigned-refusal + tamper-refusal + replay + tensor-sensitivity + clamping. **CONVERGENCE PEERS LOCKED V5k 2026-05-23** — `ConvergenceLayersLockGate` (13 facts G-CVL-1..13, env `RUN_CONVERGENCE_LAYERS_LOCK=1`) pins MEI/ESP/RVI/SML/DCA signers feeding `UpcPerformancePlanSigner.AssembleConverged` (5 schema tags + 5 namespaces + roundtrip + refusal + replay + perturbation + clamping + DCA action ladder). **HONEST CAVEAT (Law 18):** the **Blender humanoid runtime + 52 ARKit blendshapes + phoneme-driven lipsync + JUCE waveguide BGM synth + procedural shader VFX stage** all remain 0 % — only the deterministic contract+signer layer is locked. **Lock-shortcut runway is now exhausted for the UPC convergence ladder.**
5. **Phase D** — real Blender humanoid runtime + JUCE waveguide BGM synth + procedural shader stage (multi-turn, no lock-style shortcut). Trigger TBD. **← NEXT after one more lock sweep**

**V5l update (2026-05-23 night):** brother re-validated track; one more lock sweep landed before Phase D — **NoIllusion (Law-1 spine) + NES (narrative energy) + Continuity (identity witness)** consolidated under `StandingContractsLockGate` (13 facts G-SC-1..13, env `RUN_STANDING_CONTRACTS_LOCK=1`). Still pinnable next sweep: **Phoneme alignment + CMR + PLE Telugu grammar audit**.

**V6 update (2026-05-23 night) — PHASE D OPEN:** brother triggered *"brother proceed phase D blender humanoid runtime"*. Locked plan at [`docs/PHASE_D_BLENDER_HUMANOID_LOCK_PLAN.md`](../CompletedAlready/_moved/docs/PHASE_D_BLENDER_HUMANOID_LOCK_PLAN.md) (D1…D7). **D1 = ARKit 52-blendshape catalog shipped + locked** — `ArkitBlendshapeCatalog` (Apple `ARFaceAnchor.BlendShapeLocation` verbatim) + `PhaseDArkitBlendshapesLockGate` (8 facts G-PHD1-1..8, env `RUN_PHASE_D_ARKIT_LOCK=1`) **green 8/0/0 in 181 ms**. **D2..D7 LOCKED-NOT-STARTED**: D2 phoneme→ARKit weighted map, D3 keyframe emitter, D4 real Blender E2E (`RUN_REAL_BLENDER=1 + RUN_PHASE_D_E2E=1`), D5 JUCE BGM synth, D6 Geometry-Nodes ecosystem, D7 shader VFX runtime. Advance trigger: `brother proceed phase D sub-step 2`.

**V6a update (2026-05-23 night) — D2 ✅:** delivered `PhonemeArkitMap` (12 viseme + 8 emotion → weighted dict over ARKit-52) + `PhaseDPhonemeArkitMapLockGate` (9 facts G-PHD2-1..9, env `RUN_PHASE_D_PHONEME_MAP_LOCK=1`) **green 9/0/0 in 157 ms**. Canonical JSON with ordinal-sorted keys + Blake2b-256 hash pinned. Domain restricted to ARKit-52 channels; weights validated in [0,1] at construction time. **D3..D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 3`.

**V6b update (2026-05-23 night) — D3 ✅:** delivered `ArkitBlendshapeKeyframeBundle` (signed receipt, schema `rcos.pae.arkit-keyframes.v1`) + `ArkitBlendshapeKeyframeEmitter` (Ns `rcos.pae.keyframes`, Assemble/Sign/Verify) + `PhaseDArkitKeyframeEmitterLockGate` (13 facts G-PHD3-1..13, env `RUN_PHASE_D_KEYFRAMES_LOCK=1`) **green 13/0/0 in 245 ms**. Canonical keyframe order (TimeMs ASC, Channel ord ASC, Weight ASC); byte-identical replay; tamper refusal on every signed axis incl. inside-list weight tamper; empty + rest-only streams still sign. **D4..D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 4` (real Blender humanoid E2E smoke driven by this bundle, env `RUN_REAL_BLENDER=1 + RUN_PHASE_D_E2E=1`).

**V6c update (2026-05-23 night) — D4 ✅:** delivered `ArkitKeyframeBpyScriptEmitter` (Ns `rcos.pae.arkit-bpy`, signed-bundle → deterministic Blender 4.5+ Python script with PaeHead proxy + ARKit shape-keys + per-(channel,weight) `keyframe_insert` + camera/sun/Eevee Next render + BCP_OUTPUT_FRAME PNG sink + save-blend; refuses unsigned/tampered bundles at door) + `PhaseDRealBlenderE2ELockGate` (10 deterministic facts G-PHD4-1..10, env `RUN_PHASE_D_E2E_LOCK=1`) **green 10/0/0 in 244 ms** + `PhaseDRealBlenderE2ELiveTests` (real `blender --background --python` subprocess, asserts RenderedArtifact verifies + Status=RenderedByBlender45 + PNG magic on disk + bytes>1KB; honest silent skip when env unset; compiles + skip-passes 1/0/0 in 7 ms). Gated on **both** `RUN_REAL_BLENDER=1` and `RUN_PHASE_D_E2E=1`. **D5..D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 5` (JUCE/STK waveguide BGM synth bridge — real C++, multi-turn).

**V6d update (2026-05-23 night) — D5 architecture locked + D5.1 ✅:** brother asked for architect mandate. **Verdict: NO new service** — D5 hosted by existing `BgmService`. New doc [`docs/PHASE_D5_BSE_ARCHITECTURE_LOCK_PLAN.md`](../CompletedAlready/_moved/docs/PHASE_D5_BSE_ARCHITECTURE_LOCK_PLAN.md) sub-locks D5→D5.1..D5.5 with topology diagram + inviolable contracts. **D5.1 shipped:** `KarplusStrongStringKernel` (Ns `rcos.bse.waveguide.string`, pure-static digital-waveguide synth — the math STK's `Plucked` implements in C++) + `WaveguideStringSample` signed receipt + `PhaseDWaveguideStringLockGate` (10 facts G-PHD5_1-1..10, env `RUN_PHASE_D_WAVEGUIDE_STRING_LOCK=1`) **green 10/0/0 in 194 ms**. Determinism witness: SplitMix64 seed mix over (seed,instrument,SR,f0,decay) → xorshift64* noise burst → delay-line loop with damping; byte-identical replay; every axis changes the hash; bytes↔receipt cryptographic binding via VerifyBytes; synth actually rings (>1000 energy in first 64 samples). **D5.2..D5.5 + D6..D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 5.2` (banded-waveguide bar/membrane for tabla/mridangam).

**V6e update (2026-05-23 night) — D5.2 ✅:** `BandedWaveguideBarKernel` (Ns `rcos.bse.banded.bar`, pure-static banded-waveguide modal-bank synth — the math STK's `BandedWG` + `Mridangam` implement in C++, per Essl-Cook + Raman 1934) + `BandedBarSample` signed receipt + `PhaseDBandedBarLockGate` (10 facts G-PHD5_2-1..10, env `RUN_PHASE_D_BANDED_BAR_LOCK=1`) **green 10/0/0 in 243 ms**. Frozen modal preset banks locked as physical constants: tabla (5 harmonic modes 1–2–3–4–5, reflects syahi-tuned definite-pitch behaviour) + mridangam (5 stretched modes 1.00–2.01–3.02–4.03–5.04). Per-mode independent SplitMix64 seed + per-mode K-S loop + gain-normalised sum → 16-bit LE mono PCM. **Preset-bank effectiveness witness in gate (G-PHD5_2-5):** tabla vs mridangam at identical (f0,dur,SR,seed) MUST produce different PCM hashes (else preset bank is no-op). Lock register: **11 gates, 120 falsifying tests, all green.** **D5.3..D5.5 + D6..D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 5.3` (native C++ STK bridge P/Invoke, Live, `RUN_REAL_STK=1`).

**V6f update (2026-05-23 night) — D5.3 ✅ (deterministic bridge):** `PcmTolerance` + `PcmToleranceReport` (Ns `rcos.bse.native.pcm-tolerance`, sample-by-sample 16-bit LE PCM compare primitive, fields MaxAbsDeltaInt16/MeanAbsDeltaDouble/MismatchRatio + ref/candidate hashes, `IsWithin` for frozen-threshold gating) + `StkNativeBridge` (Ns `rcos.bse.native.stk`, P/Invoke shim for `stk_bridge.{dll,so}` — D5.5 JUCE host builds it; locked C ABI `stk_bridge_plucked_synth` / `stk_bridge_banded_synth`, pre-native arg validation, honest `IsNativeAvailable()` probe) + `PhaseDStkBridgeLockGate` (10 facts G-PHD5_3-1..10, env `RUN_PHASE_D_STK_BRIDGE_LOCK=1`) **green 10/0/0 in 206 ms** + `PhaseDStkBridgeLiveTests` (2 facts, env `RUN_REAL_STK=1` + `RUN_PHASE_D_STK_E2E=1`, frozen tolerance MaxAbsDelta≤8/MeanAbs≤1.0/Mismatch≤5%, honest-skip when env unset) **build+skip green 2/0/0 in 8 ms**. Witness in gate: D5.1 + D5.2 self-tolerance ≡ 0, cross-instrument KS-string vs BB-drum mismatch >50% (proves Compare is not a no-op), pre-D5.5 native must be absent (gate inverts when D5.5 lands — falsifying witness for the flip). Lock register: **12 gates, 130 falsifying tests, all green** + **1 honest-skip Live suite (2 tests)**. **D5.4..D5.5 + D6..D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 5.4` (BSE orchestrator in BgmService: raga/tala→instrument→stem-mix).

**V6g update (2026-05-23 night) — D5.4 ✅:** `BseScoreOrchestrator` (Ns `rcos.bse.score.mix`, pure-static deterministic raga/tala→multi-instrument stem-mix; composes D5.1 KS string + D5.2 BB tabla into signed mix-down bundle) + `BseScoreMix` signed receipt (per-stem hashes + final mix hash) + `PhaseDBseScoreLockGate` (10 facts G-PHD5_4-1..10, env `RUN_PHASE_D_BSE_SCORE_LOCK=1`) **green 10/0/0 in 682 ms**. Frozen presets locked as physical constants: yaman (7 just-intonation swaras), bhairavi (7 komal swaras), teentaal (16-beat cycle w/ khali on 9), roopak (7-beat cycle w/ khali on 1). Per-note + per-beat independent SplitMix64 seed mix → D5.1/D5.2 voices → stem buffers with sample-accurate offsets → gain-mixed (melody 0.65 + drum 0.55) hard-clamped int16 LE mono. **Stem-isolation witnesses (G-PHD5_4-6/7):** raga swap changes melody hash but NOT drum hash; tala swap changes drum hash but NOT melody hash — proves stems are actually independent. Lock register: **13 gates, 140 falsifying tests, all green** + **1 honest-skip Live suite (2 tests)**. **D5.5 + D6..D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 5.5` (JUCE C++ host — ships the `stk_bridge` native lib whose ABI was locked in D5.3).

**V6h update (2026-05-23 night) — D5.5 ✅ — Phase D5 COMPLETE:** Native source-tree shipped at `infra/native/stk_bridge/` — `CMakeLists.txt` (C++17 + SHARED `stk_bridge` target + optional `BCP_STK_BRIDGE_WITH_JUCE` flag), `include/stk_bridge.h` (locked C ABI mirroring D5.3 P/Invoke under `extern "C"` + `STK_BRIDGE_API` visibility macro), `src/stk_bridge.cpp` (pure-C++17 port of D5.1 KS + D5.2 BB kernels — same SplitMix64 magic constants `0x9E3779B97F4A7C15`/`0xBF58476D1CE4E5B9`/`0x94D049BB133111EB` + zero-state fallback `0xDEADBEEFCAFEF00D`, same xorshift64* shifts 13/7/17, same 2^53 noise scaler, same KS averaging-filter `(d[i0]+d[i1])*0.5*decayPerSample` loop, same int16 LE clamp; banded preset bank `tabla` + `mridangam` with stretched-mode ratios), `src/juce_host.cpp` (entirely `#if defined(BCP_STK_BRIDGE_WITH_JUCE)`-guarded `AudioIODeviceCallback` realtime monitor — opt-in only, core lib stays dependency-free), `README.md` (build instructions + Live-suite enablement) + `PhaseDJuceHostLockGate` (10 deterministic facts G-D5_5-1..10, env `RUN_PHASE_D_JUCE_HOST_LOCK=1`) **green 10/0/0 in 91 ms**. **Architect's verdict:** stock STK 5.0 cannot reach D5.3's frozen byte-tolerance band (`MaxAbsDeltaInt16 ≤ 8`) — only path is porting our own deterministic math; JUCE stays optional realtime monitor (Live-engineer convenience, not on critical path). Gate pins file presence + content invariants + ABI surface WITHOUT requiring a C++ toolchain on the test host; the actual native build+byte-tolerance witness lives in `PhaseDStkBridgeLiveTests` and turns green only after brother runs `cmake -B build && cmake --build build --config Release` inside `infra/native/stk_bridge/` and drops the produced `stk_bridge.{dll,so}` on `PATH`/`LD_LIBRARY_PATH`. G-D5_5-10 "native must be absent" gate inverts when brother lands the artifact — falsifying witness for the flip. Lock register: **14 gates, 150 falsifying tests, all green** + **1 honest-skip Live suite (2 tests)**. **Phase D5 COMPLETE: D5.1✅ D5.2✅ D5.3✅ D5.4✅ D5.5✅.** **D6..D7 still LOCKED-NOT-STARTED.** Advance triggers: `brother proceed phase D sub-step 6` (Geometry-Nodes ecosystem) OR `brother proceed phase D sub-step 7` (procedural shader VFX runtime).

**V6i update (2026-05-23 night) — D6 ✅ — Geometry-Nodes ecosystem emitter (Forest/Water/Fire/Cloth):** `EcosystemPatchSpec` signed receipt (schema `rcos.pae.gn.ecosystem.v1`, fields Kind/AreaWidthMeters/AreaDepthMeters/DensityPerSqMeter/Seed/ItemCount+hash+sig) + `EcosystemPatchSpecAssembler` (Ns `rcos.pae.gn.ecosystem`, pure-static; frozen kind whitelist ordinal-sorted `{Cloth, Fire, Forest, Water}`; ItemCount = max(1, round(W×D×density)); physical caps MaxArea=1000m, MaxDensity=10/m², MaxItems=1M; NES sign+verify pattern) + `EcosystemGeometryNodesEmitter` (Ns `rcos.pae.gn.ecosystem`, ScriptTag `rcos.pae.gn.ecosystem.v1`; emits Blender 4.5+ Python building a `BCP_GN_<Kind>` GeometryNodeTree with one of 4 **frozen GN topologies** — Forest: GridMesh→DistributePointsOnFaces→InstanceOnPoints(Cone); Water: GridMesh→SetPosition(noise-Z)→ShadeSmooth; Fire: IcoSphere→MeshToVolume→DistributePointsInVolume→InstanceOnPoints(ember); Cloth: GridMesh→SubdivisionSurface→SetPosition(low-freq noise); applies NODES modifier to host plane; Eevee Next render + BCP_OUTPUT_FRAME) + `PhaseDEcosystemGeometryNodesLockGate` (10 facts G-PHD6-1..10, env `RUN_PHASE_D_ECOSYSTEM_LOCK=1`) **green 10/0/0 in 252 ms**. Witnesses: KnownKinds verbatim 4-set, ItemCount math, byte-identical assemble+emit, 6 assembler malformed-arg refusals + 4 emitter malformed-arg refusals all namespaced, 8-axis tamper refusal (incl. Schema + ItemCount), emitter refuses unsigned spec with `spec-signature-invalid`, **4-kind topology witness** (each kind contains its signature GN node-type + all 4 scripts mutually distinct), emitter header echoes Ns/ScriptTag/Schema/Kind/Seed + Eevee Next + write_still. Lock register: **15 gates, 160 falsifying tests, all green** + **1 honest-skip Live suite (2 tests)**. Honest scope: D6 ships the GN-graph builder script + render harness; real GN evaluation lives in the live-test harness when brother runs `blender --background --python` (extending `PhaseDRealBlenderE2ELiveTests` for ecosystem rendering is a small wiring follow-up, NOT in D6's DoD). **Phase D progress: D1..D6 ✅; D7 still LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase D sub-step 7` (procedural shader VFX runtime — Eevee Next shader nodegroup library + emitter).

**V6j update (2026-05-23 night) — D7 ✅ — 🎯 PHASE D COMPLETE — Procedural shader VFX nodegroup emitter (Aura/Caustics/Glow/Smoke):** `ShaderVfxPatchSpec` signed receipt (schema `rcos.pae.shader.vfx.v1`, fields Kind/IntensityScalar/HueDegrees/Seed+hash+sig) + `ShaderVfxPatchSpecAssembler` (Ns `rcos.pae.shader.vfx`, pure-static; frozen kind whitelist ordinal-sorted `{Aura, Caustics, Glow, Smoke}`; physical caps MaxIntensity=10.0, HueDegrees ∈ [0, 360); NES sign+verify pattern) + `ShaderVfxNodegroupEmitter` (Ns `rcos.pae.shader.vfx`, ScriptTag `rcos.pae.shader.vfx.v1`; emits Blender 4.5+ Python building a `BCP_VFX_<Kind>` ShaderNodeTree with one of 4 **frozen shader topologies** — Aura: Fresnel→ColorRamp→MixRGB(hue)→Emission; Caustics: TexCoord→WaveTexture(RINGS)→ColorRamp→MixRGB(hue)→Emission; Glow: LayerWeight→ColorRamp→MixRGB(hue)→Emission; Smoke: TexCoord→NoiseTexture→ColorRamp→PrincipledVolume(hue+intensity); attaches material to host icosphere; Eevee Next render + BCP_OUTPUT_FRAME) + `PhaseDShaderVfxLockGate` (10 facts G-PHD7-1..10, env `RUN_PHASE_D_SHADER_VFX_LOCK=1`) **green 10/0/0 in 221 ms**. Witnesses: KnownKinds verbatim 4-set, sign+verify roundtrip, byte-identical assemble+emit, 6 assembler malformed-arg refusals + 4 emitter malformed-arg refusals all namespaced, 7-axis tamper refusal (incl. Schema, SpecHashBlake2b, SignatureHex), emitter refuses unsigned spec with `spec-signature-invalid`, **4-kind topology witness** (Aura=Fresnel, Caustics=TexWave, Glow=LayerWeight, Smoke=PrincipledVolume + all 4 scripts mutually distinct), emitter header echoes Ns/ScriptTag/Schema/Kind/Seed + Eevee Next + write_still. Hue degrees folded to RGB on host side via pure-static HSV→RGB (S=V=1.0) and echoed as `ShaderNodeCombineRGB` so Blender's dep-graph re-evaluates deterministically per frame. Lock register: **16 gates, 170 falsifying tests, all green** + **1 honest-skip Live suite (2 tests)**. Honest scope: D7 ships the shader-graph builder script + render harness; real Eevee Next shader compilation lives in the live-test harness when brother runs `blender --background --python` (extending `PhaseDRealBlenderE2ELiveTests` for shader-VFX rendering is a small wiring follow-up, NOT in D7's DoD). **🎯 Phase D COMPLETE: D1✅ D2✅ D3✅ D4✅ D5.1✅ D5.2✅ D5.3✅ D5.4✅ D5.5✅ D6✅ D7✅.** Next outer-trigger options live in the roadmap section below.

**V6k update (2026-05-23 night) — Phase M sub-phase M1 ✅ — Film #1 identity lock + repo hygiene:** brother triggered `brother make cinema os real` → Phase M (Real Cinematic Output) opens. **M1 = the deterministic identity floor for Film #1.** `FilmIdentityReceipt` (sealed signed record, schema `cinema.filmone.identity.v1`, 13 frozen identity fields + SpecHashBlake2b + SignatureHex) + `FilmIdentityAssembler` (Ns `cinema.filmone.identity`, pure-static; **frozen Film #1 constants** verbatim from `15_FILM_ONE_LOCK.md`: FilmId=`f1-tnarc-2026`, Title=`The Man Who Walked Through a Civilization`, Nativity=`Tamil`, Protagonist=`Ethan Caldwell`, T6 / F2 (primary) / F18 (secondary) / T720 tier / ₹7,500 ceiling / 30-min runtime; **SequenceAnchors** verbatim 6-set S1..S6; **InnovationsBound** verbatim 5-set I1..I5 — real scene comp / rigged+lipsync / adaptive BGM / world reactivity / cross-sequence IdentityHash; NES System.Text.Json canonical + Blake2b-256 + textbook RSA sign+verify pattern) + `PhaseMM1LockGate` (10 facts G-PHM1-1..10, env `RUN_PHASE_M_M1_LOCK=1`) **green 10/0/0 in 231 ms**. Repo-root `.gitignore` already contained `outputs/` (line 143, V5l audit) — M1 hygiene clause satisfied without mutation; gate pins this via repo-root resolver climbing to `BharatContentPipelineV3.slnx`. Witnesses: Ns + schema verbatim, all 10 scalar identity fields verbatim, sequence anchors verbatim 6-set, innovations 5-set with I1..I5 prefixes, sign→verify roundtrip with non-empty SpecHash+SignatureHex, byte-identical sign on same inputs, 13-axis scalar tamper refusal (FilmId/Title/Nativity/Protagonist/StoryCategory/PrimaryFormat/SecondaryFormat/RenderTier/RenderCostCeilingInr/TargetRuntimeMinutes/Schema/SignatureHex/SpecHashBlake2b), list-mutation tamper refusal (anchor truncation, anchor rename, innovation truncation), `outputs/` gitignored verbatim, `Reason(detail)` helper pins Ns prefix. Lock register: **17 gates, 180 falsifying tests, all green** + **1 honest-skip Live suite (2 tests)**. Honest scope: M1 is the deterministic identity floor for Film #1 — no render, no asset, no Blender invocation (that's M2+). Every downstream Phase M receipt will cross-bind back to this identity hash. **Phase M progress: M1✅; M2..M12 LOCKED-NOT-STARTED.** Advance trigger: `brother proceed phase M sub-step 2` (asset surface — `Film1AssetBundle` with Ethan + 4 era figures + 6 era environments).

5. **Phase M (Roadmap B) in parallel from M1** — `brother make cinema os real` (Film #1).
6. **Roadmap C** — `proceed aim` (parallel-safe).
7. **Level-3 Fusion** — *"brother continue and complete innovation"*.
8. **Computational Metaphysics (Phases 19-24)** — **post-Film#1**.
9. **Chetana-Kshetra / BRF (Phases 25-32)** — needs the 3 pending confirmations from §5 first.

**V6l update (2026-05-23 night) — 🔴 brother-alert correction · Master plan locked · Phase M M1 demoted to PROVISIONAL:** Brother audited the V6k claim that Phase M M1 was a clean ship and surfaced three truths the assistant had not stated: (1) the codebase hardcodes Krishna/Arjuna/Kurukshetra in ~150 places across Half-A (`SharedLibrary/Storyboard/StoryboardShotMatrix.cs:82` const `CastKrishnaArjuna`, `SharedLibrary/Ml/RenderDirector.cs:24` `leadName.Equals("Krishna")`, `SharedLibrary/Identity/KrishnaIdentityRig.cs` whole file, `AssetFactoryService/Services/NativityGuard.cs:36,45` hardcoded mythology vocab, `Generators.cs:263,276` string branching, `FirstMovieReferenceFaces.cs` Krishna SDXL prompts, `FirstMovieVoiceController.cs:40-41` voice-id map, `ClaudeApiService.cs:105-167` prompt examples, `LoraStyleRegistry.cs:138` Wikimedia URL, `CanonicalScript.cs` 50+ lines of Bhagavad Gita dialogue — making the 13×17=221 universal-cell promise in `03_OUTPUT_MATRIX.md` paper-only); (2) the Film#1 numbers T720 / ₹7,500 / 30 min have **zero empirical basis** — they were transcribed verbatim from `15_FILM_ONE_LOCK.md` which itself was authored before any real render existed; committing them cryptographically in V6k was premature (Law-18 violation); (3) AIM↔TASKS coverage is ≈ **30-40 %**, not 25-30 %, and four critical TASK files were entirely missing. **Brother's standing remediation order:** *"refactor that hardcoded things from the code base its not at all supposed principle even for lab practice in the industry... plan now atleast to organise your self"*. **Response (this V6l):** (a) **Master locked plan** authored at [MASTER_LOCKED_PLAN_2026_05_23.md](./MASTER_LOCKED_PLAN_2026_05_23.md) — single source of phase ordering; if any other doc disagrees, master plan wins. New ordered ladder: **Phase U → Phase A plan-consumer → FirstMovie quarantine → POC 30-sec → POC UAT → Phase M revalidate → Phase M M2..M12 → Phase E reflective → Roadmap C → Phase F → Level-3 → Metaphysics → BRF → final deploy**. (b) **4 new TASK files created:** [TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md](./TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md) (the ~150-literal refactor into signed `CharacterRegistry` / `NicheVocabularyRegistry` / `EnvironmentRegistry` / `PromptTemplateRegistry`, with Roslyn-analyzer-or-walk gate failing build on any forbidden literal outside whitelist; new Charter Rule 13), [TASK_POC_30SEC_REAL_RENDER.md](./TASK_POC_30SEC_REAL_RENDER.md) (real .mp4 ≥ 30s ≥ 720p with all 5 bound innovations witnessed, signed `Poc30sReceipt` cross-binding plan+frames+BGM+voice+mp4 hashes, brother UAT step before any Phase M advance), [TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md](./TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md) (closes Stream 2's last 15 % — Saga consumes signed UPC plan E2E, counterfactual receipt for the convergence ladder's 2nd plan, `PhaseAPlanConsumerLockGate`), [TASK_AUDIENCE_TWIN_REGEN_LOOP.md](./TASK_AUDIENCE_TWIN_REGEN_LOOP.md) (Stream 8 missing 75 % — `AudienceTwinPredictor` compile-time-only + bounded ≤3-iter `RegenLoop`, five-CIL-constraint witnesses on every output, no-LLM architectural test). (c) **Phase M M1 receipt demoted to PROVISIONAL** in §0 snapshot + §2 Roadmap-B M1 row — gate stays green (no test deleted, Law-15) but the cryptographic commitment to T720/₹7,500/30 min is now flagged as awaiting POC empirical validation; the receipt will be re-signed (or revised + re-signed if POC refutes) before any Phase M M2 start. (d) **No code changed this session** — this is a planning correction; brother's next trigger picks the next code phase from the master-plan ladder. **Lock register unchanged: 17 gates, 180 falsifying tests, all green** + **1 honest-skip Live suite (2 tests)**. **Standing alert:** every future code change must (i) check the master plan first, (ii) refuse to act if not in the locked ladder, (iii) run the Phase-U-analyzer mental check on every new file, (iv) quote empirical data not transcribed targets. Brother's *"every time I am trying to make alert"* is the last alert; the master plan is the alert-prevention contract.

---

## 10. Inviolable Charter (lock-practice charter — applies to every phase above)

1. Locked plan first, never deviate.
2. Trigger phrases only (exact, verbatim, never paraphrased).
3. No `--force`, no `--no-verify`, no `--allow-empty`, no shortcut flags ever.
4. Determinism contract — all randomness through `SeedService`, cross-component calls carry `JobId + StageId + Seed + KernelTraceId`.
5. Every primitive owns `private const string Ns = "<domain>.<axis>"` echoed in every `Reason`.
6. Sealed records, primary-ctors only; no body validators inside positional ctors.
7. Pure stateless static classes for kernel primitives.
8. Each phase ends with a Playwright gate, gated on env flag.
9. Signed artefacts: canonical JSON → Blake2b-256 → textbook RSA fixture `(D=2753, E=17, N=3233)`.
10. Default fixed UTC for fixtures: `2026-05-04T12:00:00Z`.
11. Tests filter: `--filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService"`.
12. Truthful verdicts (Law 18) — never inflate, name every fake-only / missing layer explicitly.

---

## 11. Closing rule (per brother's instruction)

This file lives at [src/MyBrotherMemory/CurrentlyWorking.md](./CurrentlyWorking.md) until every section is closed. When closed (all triggers fired, all gates green, Film #1 sealed, Level-3 fusion complete), **brother will move it verbatim into [src/CompletedAlready/](../CompletedAlready/)** as the historical record of how the AIM was crossed.

Until then: this is the live mirror of "what next".
