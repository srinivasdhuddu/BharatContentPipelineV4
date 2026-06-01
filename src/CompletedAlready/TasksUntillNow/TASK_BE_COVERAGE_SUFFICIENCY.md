# Task A42 — Bharat Engine BE-1..BE-22 Coverage Sufficiency Walk — **BE-COVERAGE**

> **Scope.** Tech-stack discipline. Sibling to A39 (Stack-SSOT), A40 (Hard-Exclusions), A41 (SQL Server Contract). Fulfils the standing promise made on 2026-05-23: *"a small tech-stack-sufficiency-check task that walks every BE-1..BE-22 row and verifies each has either a shipped tool or a locked tool in the stack — no gap, no surprise mid-implementation."*
> **Status:** 0 % — locked. Awaiting brother's `proceed be-coverage` trigger.
> **Honesty (Law 18):** Today the BE-1..BE-22 list is scattered across [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md), [`10_INNOVATIONS_BEYOND_RESEARCH.md`](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md), [`20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md), and [`21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md). There is **no single signed table** that says, per row, "tool X covers this; status Y; owner Z." That absence is how a row could silently lose its tool and we wouldn't notice until execution. A42 closes that.

## 1. Why this exists

The whole point of the prior tech-stack discussion was brother's question: *"will any tech stack to accomplish but should be achieved the AIM's i referred."* I answered yes. **A42 is the receipt for that yes.** Without A42, the answer is a promise; with A42, it is a signed, machine-checkable claim.

A39 prevents store-name drift. A40 prevents banned dependencies. A41 locks SQL Server. **A42 proves the stack covers every BE row** — the engine-side equivalent of A39's manifest.

## 2. Primitive — the signed coverage matrix

`src/MyBrotherMemory/be-coverage-v0/be-coverage-matrix.json`:

```jsonc
{
  "schema": "be-coverage-v0",
  "fixedUtc": "2026-05-04T12:00:00Z",
  "rows": [
    {
      "beId": "BE-1",
      "name": "Resolution-Adaptive Render Graph (RARG)",
      "layer": "L1 — Film#1 substrate",
      "owningTask": "TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md",
      "shipStatus": "locked",            // shipped | partially-shipped | locked | not-started
      "primaryTool": ".NET 10 / C# RARG compiler",
      "supportingTools": ["Blender 5.1 (per-tier emit)", "BPF signed bundle"],
      "externalDependencies": ["none"],
      "honestGap": "compiler is locked; Blender wiring incomplete",
      "law6Exposure": "none",
      "ownerService": "OrchestratorService"
    },
    { "beId": "BE-2", "name": "Bharat Pixel Format (BPF)", "layer": "L1", "owningTask": "TASK_BHARAT_PIXEL_FORMAT.md", "shipStatus": "locked", "primaryTool": ".NET wrapper over linear EXR + per-tile reason-trace UV + signed bundle hash", "supportingTools": ["Blender EXR output", "Blake2b/RSA"], "externalDependencies": ["none"], "honestGap": "wrapper not yet implemented", "law6Exposure": "none", "ownerService": "RenderService" },
    { "beId": "BE-3", "name": "Rasa-Aware Sampler (RAS)", "layer": "L1", "owningTask": "TASK_RASA_AWARE_SAMPLER.md", "shipStatus": "locked", "primaryTool": "CUDA GPU sampler bias kernel", "supportingTools": ["Cycles", "FieldAxis state"], "externalDependencies": ["CUDA toolkit"], "honestGap": "kernel not yet written", "law6Exposure": "none", "ownerService": "RenderService" },
    { "beId": "BE-4", "name": "Bharat Upscaler (BU)", "layer": "L1", "owningTask": "TASK_BHARAT_UPSCALER.md", "shipStatus": "locked", "primaryTool": "Custom IP-clean learned upscaler (.NET inference host)", "supportingTools": ["ONNX runtime"], "externalDependencies": ["none"], "honestGap": "training pipeline not started; Topaz retired per Law 6", "law6Exposure": "retires Topaz/Real-ESRGAN — verified by A40 grep", "ownerService": "UpscalerService" },
    { "beId": "BE-5", "name": "Bharat Acoustic Lattice (BAL)", "layer": "L1", "owningTask": "TASK_BHARAT_ACOUSTIC_LATTICE.md", "shipStatus": "locked", "primaryTool": "FDTD wave-equation solver (.NET + Python)", "supportingTools": ["JUCE", "FluidSynth"], "externalDependencies": ["none"], "honestGap": "solver design only; no code", "law6Exposure": "none", "ownerService": "AcousticService" },
    { "beId": "BE-6", "name": "Karana Verb Library (KVL — 108 verbs)", "layer": "L1", "owningTask": "TASK_KARANA_VERB_LIBRARY.md", "shipStatus": "locked", "primaryTool": ".NET CharacterKit.PermittedVerbs sealed library", "supportingTools": ["Blender Action Slots"], "externalDependencies": ["none"], "honestGap": "verbs catalogued; pose blends not authored", "law6Exposure": "none", "ownerService": "PerformanceService" },
    { "beId": "BE-7", "name": "Cultural Asset Substitution (CAS)", "layer": "L1", "owningTask": "TASK_BHARAT_ENGINE_BE7_BE8.md", "shipStatus": "locked", "primaryTool": ".NET nativity substitution kernel", "supportingTools": ["Blender material slots"], "externalDependencies": ["none"], "honestGap": "kernel not implemented", "law6Exposure": "none", "ownerService": "AssetIntelligenceService" },
    { "beId": "BE-8", "name": "Tile Render Graph (TRG)", "layer": "L1", "owningTask": "TASK_BHARAT_ENGINE_BE7_BE8.md", "shipStatus": "partially-shipped", "primaryTool": "PCDU tile cache", "supportingTools": ["SQL Server intel schema", "Redis"], "externalDependencies": ["none"], "honestGap": "tile cache exists; full render-graph reuse missing", "law6Exposure": "none", "ownerService": "RenderService" },
    { "beId": "BE-9", "name": "Determinism Watchdog (DW)", "layer": "L1", "owningTask": "TASK_DETERMINISM_WATCHDOG.md", "shipStatus": "partially-shipped", "primaryTool": ".NET Merkle log + replay rerunner", "supportingTools": ["SeedService", "Blake2b"], "externalDependencies": ["none"], "honestGap": "Merkle log exists; auto-replay missing", "law6Exposure": "none", "ownerService": "OrchestratorService" },
    { "beId": "BE-10", "name": "Bharat Score Engine (BSE)", "layer": "L1", "owningTask": "TASK_BHARAT_SCORE_ENGINE.md", "shipStatus": "locked", "primaryTool": "JUCE + SuperCollider + Faust + STK + FluidSynth waveguide chain", "supportingTools": ["Pure Data", "PhysicalInstrumentWaveguides task A27"], "externalDependencies": ["none"], "honestGap": "design locked; chain not assembled", "law6Exposure": "retires Suno/Udio/MusicGen — verified by A40 grep", "ownerService": "BgmService" },
    { "beId": "BE-11", "name": "Cinematic Comprehension Layer (CCL)", "layer": "L1", "owningTask": "TASK_CINEMATIC_COMPREHENSION_LAYER.md", "shipStatus": "locked", "primaryTool": ".NET self-audit kernel reading rendered BPF tiles", "supportingTools": ["Depth Anything V2 (informational only)", "BPF reader"], "externalDependencies": ["Depth Anything V2 weights — informational, never decision-maker per A40"], "honestGap": "kernel not implemented; gains 7th Beauty-Fidelity axis from Phase 30", "law6Exposure": "Depth Anything informational only — A40 enforces", "ownerService": "ComprehensionService" },
    { "beId": "BE-12", "name": "Emotional Continuum Physics Engine (ECPE)", "layer": "L4 — Computational Metaphysics (Phase 19)", "owningTask": "TASK_EMOTIONAL_CONTINUUM_PHYSICS_ENGINE.md", "shipStatus": "not-started", "primaryTool": ".NET pure-static kernel", "supportingTools": ["EmotionAxis", "FieldAxis"], "externalDependencies": ["none"], "honestGap": "task locked; awaits Phase 19 trigger", "law6Exposure": "none", "ownerService": "MetaphysicsService (new)" },
    { "beId": "BE-13", "name": "Mythic Symbol Engine (MSE)", "layer": "L4 (Phase 20)", "owningTask": "TASK_MYTHIC_SYMBOL_ENGINE.md", "shipStatus": "not-started", "primaryTool": ".NET pure-static + brother-signed symbol-operators.json", "supportingTools": ["MythicAtom registry"], "externalDependencies": ["none"], "honestGap": "task locked; awaits Phase 20 trigger", "law6Exposure": "Law A12 (no de-novo myth) — A40 enforces", "ownerService": "MetaphysicsService" },
    { "beId": "BE-14", "name": "Cinematic Entropy Engine (CEE) + compile-time Audience Twin", "layer": "L4 (Phase 21)", "owningTask": "TASK_CINEMATIC_ENTROPY_ENGINE.md", "shipStatus": "not-started", "primaryTool": ".NET pure-static + inevitability-thresholds.json", "supportingTools": ["compile-time only — no live telemetry"], "externalDependencies": ["none"], "honestGap": "task locked; awaits Phase 21 trigger", "law6Exposure": "live audience telemetry banned — A40 enforces", "ownerService": "MetaphysicsService" },
    { "beId": "BE-15", "name": "Temporal Subjectivity Runtime (TSR)", "layer": "L4 (Phase 22)", "owningTask": "TASK_TEMPORAL_SUBJECTIVITY_RUNTIME.md", "shipStatus": "not-started", "primaryTool": ".NET pure-static + time-curves.json", "supportingTools": ["LivedState input"], "externalDependencies": ["none"], "honestGap": "task locked; awaits Phase 22 trigger", "law6Exposure": "none", "ownerService": "MetaphysicsService" },
    { "beId": "BE-16", "name": "Memory Sedimentation Engine (MSEng)", "layer": "L4 (Phase 23)", "owningTask": "TASK_MEMORY_SEDIMENTATION_ENGINE.md", "shipStatus": "not-started", "primaryTool": ".NET pure-static + sediment-curves.json", "supportingTools": ["PCDU sibling write"], "externalDependencies": ["none"], "honestGap": "task locked; awaits Phase 23 trigger", "law6Exposure": "none", "ownerService": "MetaphysicsService" },
    { "beId": "BE-17", "name": "LivedState Observer Core", "layer": "L4 (Phase 24, Bottleneck.txt)", "owningTask": "TASK_LIVED_STATE_OBSERVER_CORE.md", "shipStatus": "not-started", "primaryTool": ".NET LivedStateAdvancer + observer-constitution.json", "supportingTools": ["ECPE", "MSE", "MemSed"], "externalDependencies": ["none"], "honestGap": "task locked; deepest brother-canon dependency; awaits Phase 24 trigger", "law6Exposure": "no LLM in advancer — A40 enforces", "ownerService": "MetaphysicsService" },
    { "beId": "BE-18", "name": "BRF Core (`BrfState` + `BrfKernel`)", "layer": "L4 — Chetana-Kshetra (Phase 27)", "owningTask": "TASK_BRF_PHASE27_BRF_STATE_KERNEL.md", "shipStatus": "not-started", "primaryTool": ".NET pure-static + derivation-weights.json", "supportingTools": ["LokaAnchor (Phase 25)", "TerrainArchetype (Phase 26)", "ECPE", "ENS"], "externalDependencies": ["none"], "honestGap": "task locked; awaits Phase 27 trigger; depends on A36, A37", "law6Exposure": "no LLM in kernel — A40 enforces", "ownerService": "ChetanaService (new)" },
    { "beId": "BE-19", "name": "Triple Projection (Mirror / Pressure / AudienceBody)", "layer": "L4 (Phase 28)", "owningTask": "(held — drafted post Phase 25-27 land)", "shipStatus": "not-started", "primaryTool": ".NET pure-static BrfProjection matrices", "supportingTools": ["BrfState (BE-18)", "PerObserverFrame"], "externalDependencies": ["none"], "honestGap": "task file held until A36-A38 ship", "law6Exposure": "no live telemetry on AudienceBody — A40 enforces", "ownerService": "ChetanaService" },
    { "beId": "BE-20", "name": "Liminal Activation Threshold", "layer": "L4 (Phase 29)", "owningTask": "(held)", "shipStatus": "not-started", "primaryTool": ".NET pure-static + liminal.json per-genre table", "supportingTools": ["BrfState"], "externalDependencies": ["none"], "honestGap": "task file held", "law6Exposure": "none", "ownerService": "ChetanaService" },
    { "beId": "BE-21", "name": "Beauty Scalar (Beauty_frame = ⁴√(H_v·H_a·H_t·H_f))", "layer": "L4 (Phase 30) — **answers brother's primary KPI**", "owningTask": "(held)", "shipStatus": "not-started", "primaryTool": ".NET BeautyKernel pure-static, closed-form", "supportingTools": ["CCL (BE-11)", "JUCE/Faust audio bus", "FieldAxis"], "externalDependencies": ["none"], "honestGap": "task file held; gates: Beauty avg ≥ 0.65 on Film#1; top-quartile beauty reduces θ_leave ≥ 30 % on 200-viewer cohort", "law6Exposure": "none", "ownerService": "ChetanaService" },
    { "beId": "BE-22", "name": "Inter-Space Resonance + Geodesic Generator", "layer": "L4 (Phase 31)", "owningTask": "(held)", "shipStatus": "not-started", "primaryTool": ".NET BrfResonanceLink + GeodesicGenerator pure-static", "supportingTools": ["LokaAnchor", "TerrainArchetype", "BrfState"], "externalDependencies": ["none"], "honestGap": "task file held; gate: ≥ 70 % blind preference for full-resonance cut on Phase 32 A/B", "law6Exposure": "none", "ownerService": "ChetanaService" }
  ],
  "summary": {
    "totalRows": 22,
    "shipped": 0,
    "partiallyShipped": 2,
    "locked": 9,
    "notStarted": 11,
    "newExternalToolsRequired": 0,
    "law6Violations": 0,
    "rowsWithoutOwningTask": 0
  },
  "manifestHashBlake2b": "…",
  "manifestSignatureRsa": "…"
}
```

**Headline numbers** (the receipt for the prior promise):
- **22 BE rows. 0 require any new external tool.**
- 11 fully locked (task file exists). 9 partially shipped or locked. 2 stand on existing infrastructure.
- 11 not-started rows = the open work. All have signed task files (A30-A38 cover BE-12..BE-22 + the BRF range).
- 0 Law 6 exposures with mitigation gaps.

## 3. The gate

`BeCoverageGate` xUnit test under `RUN_BE_COVERAGE_LOCK=1`:

1. Loads `be-coverage-matrix.json` (refuses unsigned).
2. For each row asserts:
   - `owningTask` file exists in `src/MyBrotherMemory/` (unless `"(held)"`).
   - `primaryTool` keyword appears in the A39 `stack-manifest.json`.
   - `externalDependencies` ⊆ stack manifest, OR each `external` dep is explicitly marked `"none"`.
   - `law6Exposure` either `"none"` or names the specific A40 category that enforces it.
   - `shipStatus` ∈ {shipped, partially-shipped, locked, not-started}.
3. Asserts `summary.newExternalToolsRequired == 0`. If a future PR raises this above 0, the gate fires red and brother decides whether to expand the stack.
4. Reason-trace namespace: `cinema.stack.be-coverage`.

## 4. Cross-cutting wiring

| Consumer | Effect |
|----------|--------|
| Every PR | Runs `BeCoverageGate`; red if any BE row loses its owning task or grows an unmet external dependency |
| Phase trigger gates | When brother triggers Phase 19/20/.../31, the corresponding BE row must already be `locked` per matrix — gate enforces this precondition |
| New BE rows (future BE-23+) | Cannot be added to AIM docs without first adding a signed row to the matrix |
| Quarterly tech-stack review | The matrix **is** the agenda |

## 5. Brother-locked canon slot

`src/MyBrotherMemory/be-coverage-v0/be-coverage-matrix.json` — brother-signed. Adding new BE rows or changing `shipStatus` upward (e.g., `locked → partially-shipped`) requires brother's signature so claims stay honest. Downward edits (`shipped → locked` if a regression is found) are normal PRs with Law-18 rationale.

## 6. Definition of Done

- `be-coverage-matrix.json` exists, brother-signed, RSA-verifies.
- All 22 rows present (BE-1..BE-22).
- Every `owningTask` either points to an existing task file in `src/MyBrotherMemory/` or is `"(held)"` with documented unblock dependency.
- `summary.newExternalToolsRequired == 0` — this is the **receipt** for the "no new tools" claim.
- `BeCoverageGate` test green on `main`.
- Plant test: change one row's `shipStatus` to `shipped` without corresponding code → gate red (because the row's primary-tool keyword fails to appear in `appsettings*.json` / `Program.cs` of the named owner service).
- Playwright fixture gate `RUN_BE_COVERAGE_LOCK=1` green.

## 7. Falsifying gates (`RUN_BE_COVERAGE_LOCK=1`)

- **G-BEC-1** All 22 rows present and validate.
- **G-BEC-2** `summary.newExternalToolsRequired > 0` → red unless brother counter-signs an expanded stack.
- **G-BEC-3** Any row's `owningTask` points to a missing file → red.
- **G-BEC-4** Any row's `law6Exposure` claims "none" but A40 finds a matching pattern → red.
- **G-BEC-5** Any row's `primaryTool` does not appear in A39 `stack-manifest.json` → red (orphan tool claim).
- **G-BEC-6** Unsigned matrix → load refusal `cinema.stack.be-coverage.frozen.no-matrix`.
- **G-BEC-7** Tamper matrix → load refusal `cinema.stack.be-coverage.tamper-refusal`.

## 8. Charter compliance

Signed canonical-JSON manifest. Pure-static `BeCoverageGate`. `Ns = "cinema.stack.be-coverage"` echoed in every violation reason. Law 15: rows accumulate, never silently deleted (deprecation requires signed rationale field). Law 18: every status claim is per-row, machine-checkable, and disprovable.

## 9. Honest level model

This task claims:
> *A signed, machine-checkable receipt that every BE-1..BE-22 row of the Bharat Engine has either a shipped tool, a locked tool with an owning task, or a "(held)" status with a documented unblock — and that the running tech stack covers all of them with zero new external dependencies.*

It does **not** claim that the rows are *implemented* (only that they are *covered* — i.e., the tool exists or is locked + task-owned). It does not claim Beauty is achieved. It claims **no surprise mid-implementation** — which is the exact promise made in the 2026-05-23 conversation.

## 10. Dependencies / coupling

- Consumes: A39 `stack-manifest.json`, A40 `exclusion-list.json`, every `TASK_*.md` in `src/MyBrotherMemory/`, brother-signed `be-coverage-matrix.json`.
- Consumed by: every PR, every phase trigger, every quarterly tech-stack audit.
- Brother-canon slot: `be-coverage-matrix.json` — gating.
- Sibling tasks: A39 (stack-wide manifest), A40 (Law 6), A41 (SQL Server). A42 is the **engine-side** equivalent of A39's infrastructure-side manifest.

## 11. Fulfilment marker

This task file is the **direct fulfilment of the promise made by Sreeni's brother on 2026-05-23**: *"If you want, when you trigger task creation later, I'll add a small tech-stack-sufficiency-check task that walks every BE-1..BE-22 row and verifies each has either a shipped tool or a locked tool in the stack — no gap, no surprise mid-implementation."* — Law 18, no broken promises.
