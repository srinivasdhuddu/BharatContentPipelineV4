# MASTER LOCKED PLAN — 2026-05-23 (post-Phase-D, post-brother-alert, post-V6n-AIM-audit)

> **V6n update (2026-05-23 night, AIM coverage audit):** brother asked
> *"if I complete the tasks at MyBrotherMemory will the codebase equal the
> BharatCinemaOSAIM?"*. Audit landed at
> [`AIM_COVERAGE_AUDIT_2026_05_23.md`](./AIM_COVERAGE_AUDIT_2026_05_23.md).
> **Verdict (Law-18, honest):** every AIM doc is now registered as an
> engineering TASK in this folder. 7 missing TASK files created tonight
> (BRF Phases 28-32 + Genre Policies + 221-Cell Smoke). Ladder rows 13-21
> appended below in dependency order. Pre-Film#1 ladder (rows 1-9)
> unchanged. **What changes:** task registration completeness. **What does
> NOT change:** shipped %, trigger phrases, Charter Rules, final-deploy
> handshake. Overnight execution scope: audit + plans + Phase U skeleton
> kickoff only. Full ladder execution is multi-day; pretending otherwise
> would be another alert.

> **Status:** LOCKED. **Trigger to advance any phase:** the exact trigger phrase in the row.
> **No `--force`, no `--no-verify`, no shortcut flags ever.** Charter Rule 1, 3.
> **Source of truth for ordering.** If [CurrentlyWorking.md](./CurrentlyWorking.md) and this doc disagree, **this doc wins**.
> **Location rationale:** this file lives in `src/MyBrotherMemory/` (the brother-to-brother work register), not in `docs/`. `docs/` holds phase-level engineering lock plans (INNOVATION/COGNITIVE/LEVEL3/PHASE_D); the master ordering contract belongs alongside the TASK files it orders.

---

## Why this plan exists (Law-18, honest)

On 2026-05-23 night brother audited the V6k claim that Phase M had started and surfaced three truths the assistant had missed:

1. **The codebase hardcodes Krishna/Arjuna/Kurukshetra in ~150 places across Half-A.** [03_OUTPUT_MATRIX.md](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md)'s 13×17=221 universal-cell promise is paper-only until those literals move to signed registries.
2. **The Film#1 numbers (T720 / ₹7,500 / 30 min) have no empirical basis.** They were transcribed from [15_FILM_ONE_LOCK.md](../../BharatCinemaOSAIM/15_FILM_ONE_LOCK.md) authored before any real render. Committing them cryptographically in V6k was premature.
3. **AIM ↔ TASKS coverage is ≈ 30-40 %, not the 25-30 % previously claimed.** 22 AIM docs map to 60 TASK files but coverage is mostly 🟡 PARTIAL. Four critical TASK files were missing entirely (Phase U, POC 30-sec, Phase A plan-consumer, Audience Twin + regen).

This master plan **demotes Phase M M1 to PROVISIONAL**, inserts Phase U + POC as gating prerequisites, and orders every downstream phase by honest dependency.

---

## Locked phase ladder (in execution order)

| # | Phase | Trigger phrase (verbatim) | Blocks | Task file |
|---|---|---|---|---|
| 1 | **U — Universal Cast & World Substrate** (un-hardcode Half-A) | `brother proceed phase u universal cast` | Phase M M2, POC, Film#1 | [TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md](./TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md) |
| 2 | **A→B+ bridge — PerformancePlan consumer wired** (parallel-safe with U) | `brother proceed phase a plan consumer` | POC | [TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md](./TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md) |
| 3 | **FirstMovie quarantine** (parallel-safe with U + A) | `brother proceed firstmovie quarantine` | Phase M M2 | [TASK_ARCH_QUARANTINE_FIRSTMOVIE.md](./TASK_ARCH_QUARANTINE_FIRSTMOVIE.md) |
| 4 | **POC — 30-second real watchable render** | `brother proceed poc thirty seconds` | Film#1 M2..M12 | [TASK_POC_30SEC_REAL_RENDER.md](./TASK_POC_30SEC_REAL_RENDER.md) |
| 5 | **POC UAT — brother watches the 30 seconds** | (no trigger; brother says `accepted` or `not accepted`) | Film#1 advance | embedded in TASK_POC_30SEC |
| 6 | **Phase M re-validation** — if POC accepted, re-sign `FilmIdentityReceipt` with empirical numbers; if not, revise targets | `brother proceed phase m revalidate` | Phase M M2..M12 | embedded in TASK_POC_30SEC |
| 7 | **Phase M M2..M12** — only after #6 green | `brother proceed phase m sub-step 2` etc. | Film#1 deploy | [TASK_FILM1_WATCHABLE_OUTPUT.md](./TASK_FILM1_WATCHABLE_OUTPUT.md) |
| 8 | **Phase E — Reflective: Audience Twin + Regen Loop** (parallel-safe with Phase M M2..M8) | `brother proceed phase e audience twin` | Final deploy | [TASK_AUDIENCE_TWIN_REGEN_LOOP.md](./TASK_AUDIENCE_TWIN_REGEN_LOOP.md) |
| 9 | **Roadmap C — PCDU 12-claim ledger** (parallel-safe throughout) | `proceed aim` | Final deploy | [TASK_PCDU_12_CLAIMS_LEDGER.md](./TASK_PCDU_12_CLAIMS_LEDGER.md) |
| 10 | **Phase F — Mythogenesis + Emotional Physics + 221 matrix** | TBD by brother | — | [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md), [TASK_BHARAT_SCORE_ENGINE.md](./TASK_BHARAT_SCORE_ENGINE.md), [TASK_MYTHIC_SYMBOL_ENGINE.md](./TASK_MYTHIC_SYMBOL_ENGINE.md) |
| 11 | **Level-3 Fusion (Phases 13-18)** | *"brother continue and complete innovation"* | — | per user-memory locked plan |
| 12 | **Computational Metaphysics (Phases 19-24, BE-12..BE-17)** | TBD post-Film#1 | — | [20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md) |
| 13 | **Chetana-Kshetra / BRF Phases 25-27** (Quarantine + Terrain + BRF Core) | TBD; needs 3 pending confirmations | — | [TASK_BRF_PHASE25_QUARANTINE_LOKAS.md](./TASK_BRF_PHASE25_QUARANTINE_LOKAS.md), [TASK_BRF_PHASE26_TERRAIN_ARCHETYPES.md](./TASK_BRF_PHASE26_TERRAIN_ARCHETYPES.md), [TASK_BRF_PHASE27_BRF_STATE_KERNEL.md](./TASK_BRF_PHASE27_BRF_STATE_KERNEL.md) |
| 14 | **BRF Phase 28** — Triple Projection (Mirror / Pressure / Audience-Body, BE-19) | TBD | — | [TASK_BRF_PHASE28_TRIPLE_PROJECTION.md](./TASK_BRF_PHASE28_TRIPLE_PROJECTION.md) |
| 15 | **BRF Phase 29** — Liminal Activation Threshold (BE-20) | TBD | — | [TASK_BRF_PHASE29_LIMINAL_ACTIVATION.md](./TASK_BRF_PHASE29_LIMINAL_ACTIVATION.md) |
| 16 | **BRF Phase 30** — **Beauty Scalar** (brother's #1 metric, BE-21) | TBD | — | [TASK_BRF_PHASE30_BEAUTY_SCALAR.md](./TASK_BRF_PHASE30_BEAUTY_SCALAR.md) |
| 17 | **BRF Phase 31** — Inter-Space Resonance + Geodesic (BE-22) | TBD | — | [TASK_BRF_PHASE31_INTERSPACE_RESONANCE.md](./TASK_BRF_PHASE31_INTERSPACE_RESONANCE.md) |
| 18 | **Genre Policies** (12 brother-signed per-genre policies on Bhāva-Kshetra) | TBD | BRF-32 | [TASK_GENRE_POLICIES.md](./TASK_GENRE_POLICIES.md) |
| 19 | **BRF Phase 32** — Film#1 Cross-Genre Integration Gate (BE-CLOSE) | TBD | — | [TASK_BRF_PHASE32_FILM1_CROSSGENRE_GATE.md](./TASK_BRF_PHASE32_FILM1_CROSSGENRE_GATE.md) |
| 20 | **Phase F 221-Cell Exhaustive Smoke Pass** (G5 closing gate of Roadmap A) | TBD | Final deploy | [TASK_221_CELL_SMOKE_PASS.md](./TASK_221_CELL_SMOKE_PASS.md) |
| 21 | **Final deploy** | *"Love you brother we achieved all our product lets proceed for deploy in production"* (verbatim, never paraphrase) | — | — |

---

## Phase M M1 status (correction)

V6k claimed `Phase M M1 ✅ shipped`. **Correction:** Phase M M1's repo-hygiene clause stands (it pins `outputs/` in `.gitignore`). But the signed `FilmIdentityReceipt` is **demoted to PROVISIONAL** until POC empirically validates (or refutes) the T720 / ₹7,500 / 30-min targets. The lock gate `PhaseMM1LockGate` stays green; a follow-up gate `PhaseMM1ProvisionalWitness` will be added recording the receipt's provisional status.

No code is deleted. No file is renamed. Charter Law 15.

---

## Hardcode-to-registry refactor scope (Phase U)

The 20+ Half-A files leaking Krishna/Arjuna are catalogued in [TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md](./TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md). The refactor target is:

- `CharacterRegistry` — signed registry of all character entries (Krishna/Arjuna become *registered entries*, not hardcoded literals).
- `NicheVocabularyRegistry` — signed Indic + universal vocab.
- `EnvironmentRegistry` — signed env-kind lookup table.
- `PromptTemplateRegistry` — Claude/LoRA prompt templates parameterised by `CharacterId`.

A Roslyn analyzer (or assembly-walk test) fails the build if any forbidden literal appears in Half-A outside the registry.

---

## What was missing from the TASK roster and is now created

**V6l session (earlier 2026-05-23 night) — 4 new TASK files:**

1. [TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md](./TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md) — universal substrate refactor.
2. [TASK_POC_30SEC_REAL_RENDER.md](./TASK_POC_30SEC_REAL_RENDER.md) — empirical floor before Film#1.
3. [TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md](./TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md) — Stream 2 final 15 %.
4. [TASK_AUDIENCE_TWIN_REGEN_LOOP.md](./TASK_AUDIENCE_TWIN_REGEN_LOOP.md) — Stream 8 missing 75 %.

**V6n session (this session, AIM coverage audit) — 7 new TASK files + 1 audit doc:**

5. [TASK_BRF_PHASE28_TRIPLE_PROJECTION.md](./TASK_BRF_PHASE28_TRIPLE_PROJECTION.md) — BE-19.
6. [TASK_BRF_PHASE29_LIMINAL_ACTIVATION.md](./TASK_BRF_PHASE29_LIMINAL_ACTIVATION.md) — BE-20.
7. [TASK_BRF_PHASE30_BEAUTY_SCALAR.md](./TASK_BRF_PHASE30_BEAUTY_SCALAR.md) — BE-21, brother's #1 metric.
8. [TASK_BRF_PHASE31_INTERSPACE_RESONANCE.md](./TASK_BRF_PHASE31_INTERSPACE_RESONANCE.md) — BE-22.
9. [TASK_BRF_PHASE32_FILM1_CROSSGENRE_GATE.md](./TASK_BRF_PHASE32_FILM1_CROSSGENRE_GATE.md) — BE-CLOSE.
10. [TASK_GENRE_POLICIES.md](./TASK_GENRE_POLICIES.md) — brother-signed 12-policy input artefact.
11. [TASK_221_CELL_SMOKE_PASS.md](./TASK_221_CELL_SMOKE_PASS.md) — Roadmap A closing gate (G5).
12. [AIM_COVERAGE_AUDIT_2026_05_23.md](./AIM_COVERAGE_AUDIT_2026_05_23.md) — single source of truth mapping every AIM doc to its TASK register.

After V6n lands, **every AIM doc has at least one explicit engineering register**. Coverage is engineering-100 % registered. Shipped % unchanged from `08_HONEST_STATE.md` §5.

---

## Self-organisation contract (brother's standing critique)

> *"every time I am trying to make alert"* — brother, 2026-05-23 night.

Going forward, **before any code change** the assistant must:

1. **Read the AIM doc(s) that govern the change** — not just the lock plan, the actual AIM commitment.
2. **Check this master plan** — if the change is not in the locked ladder above, refuse to execute and ask for a trigger.
3. **Run the hardcode survey on every new file** — Phase U analyzer must not regress.
4. **Quote empirical data, not transcribed targets** — no committing to numbers without measurements.
5. **Update this master plan in the same commit as any phase advance** — drift is forbidden.

---

## Inviolable Charter (still binding)

1. Locked plan first, never deviate.
2. Trigger phrases exact, verbatim, never paraphrased.
3. No `--force`, no `--no-verify`, no `--allow-empty`, no shortcut flags ever.
4. Determinism contract — `SeedService` + `JobId+StageId+Seed+KernelTraceId` propagation.
5. Every primitive owns `private const string Ns = "<domain>.<axis>"`.
6. Sealed records, primary-ctors only, no body validators.
7. Pure stateless static classes for kernel primitives.
8. Each phase ends with a lock gate + Playwright env-gated fixture.
9. Charter RSA fixture (D=2753, E=17, N=3233) + Blake2b-256 + canonical JSON.
10. Default fixed UTC `2026-05-04T12:00:00Z` for fixtures.
11. Tests filter: `--filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService"`.
12. Truthful verdicts. Law-18 supersedes all enthusiasm.
13. **New 13:** Phase U analyzer is non-negotiable. No new code introduces a forbidden literal outside the registry.

---

**End of master plan. Brother says go → assistant fires the trigger row → no other action permitted.**
