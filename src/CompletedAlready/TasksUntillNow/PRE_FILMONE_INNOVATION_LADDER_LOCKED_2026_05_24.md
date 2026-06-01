# Pre-Film#1 Innovation Ladder — LOCKED 2026-05-24

> **Charter Rule 1.** This file is the locked plan. Written **before** any
> code. No deviation. No reordering. No skipping. No "let's just do
> Film#1 first". Charter Rule 12 verdict on past behaviour: I was
> negligently funneling brother toward POC / FirstMovie when 11 of the
> 20 named Cinema OS innovations were still paper. Acknowledged.
> Corrected here.

> **Brother's directive (verbatim, 2026-05-24):**
> *"All these 20 except poc's or first movie and cloud work should be
> completed right ?"* — **Yes.** *"yes but should be completed without
> miss and you should ensured all these fully completed no negligency
> again pls"* — **Acknowledged. Locked.**

## 0. Inviolable scope

- **In scope (this ladder, N1..N17):** every innovation in
  [`BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md`](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md)
  §6 (hard-contract upgrade), §7, §11, §12, §13, §14, §15 (BE-1..BE-9),
  §16, §17, §18.
- **Out of scope (this ladder, deferred by brother's own §20.4
  scoping):** §20 BE-12..BE-17 Computational Metaphysics Layer
  (post-Film#1, Level 4).
- **Out of scope (this ladder, by brother's directive):** POC 30-sec,
  FirstMovie Phase M, cloud-render lane, real-binary Blender/Piper/
  Ffmpeg E2E. These **only fire after N17 closes green**.
- **Already shipped (do not redo):** §1, §2, §3, §4, §5, §8, §9, §10
  (substrate + CIL + Charter + memory).

## 1. The 17-rung ladder

Each rung = one trigger phrase, one locked sub-plan file, one lock
gate (≥10 falsifying facts, env-flag-gated, charter RSA triple), one
truthful verdict to brother before the next trigger fires.

| Rung | § | Innovation | Task spec | Trigger phrase (brother only) |
|---:|---|---|---|---|
| **N1** | §12 | `RenderTierPermission` signed token | [TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md](TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md) | `brother proceed n1 render tier permission` |
| **N2** | §16 | RARG (BE-1) Resolution-Adaptive Render Graph | [TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md](TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md) | `brother proceed n2 rarg` |
| **N3** | §6-hard | Counterfactual cinema as **plan contract** | (upgrade of V6p A.1 receipt to hard plan field) | `brother proceed n3 counterfactual contract` |
| **N4** | §7 | Privacy-budgeted nativity adaptation (17 lanes) | [TASK_PRIVACY_BUDGET_INTEGRATION.md](TASK_PRIVACY_BUDGET_INTEGRATION.md) | `brother proceed n4 privacy budget nativity` |
| **N5** | §14 | AAD Autonomous Artistic Director | [TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md](TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md) | `brother proceed n5 aad` |
| **N6** | §17a | BSE Bharat Score Engine — conductor + raga grammar | [TASK_BHARAT_SCORE_ENGINE.md](TASK_BHARAT_SCORE_ENGINE.md) | `brother proceed n6 bse conductor` |
| **N7** | §17b | Physical-instrument waveguides | [TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md](TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md) | `brother proceed n7 waveguides` |
| **N8** | §15.BE-5 | BAL Bharat Acoustic Lattice | [TASK_BHARAT_ACOUSTIC_LATTICE.md](TASK_BHARAT_ACOUSTIC_LATTICE.md) | `brother proceed n8 bal` |
| **N9** | §15.BE-6 | KVL Karana Verb Library (108 verbs) | [TASK_KARANA_VERB_LIBRARY.md](TASK_KARANA_VERB_LIBRARY.md) | `brother proceed n9 kvl` |
| **N10** | §11+§13 | Antaranga 13th-loka + soul-affinity refusal ledger | [TASK_ANTARANGA_13TH_LOKA.md](TASK_ANTARANGA_13TH_LOKA.md) | `brother proceed n10 antaranga` |
| **N11** | §15.BE-2 | BPF Bharat Pixel Format | [TASK_BHARAT_PIXEL_FORMAT.md](TASK_BHARAT_PIXEL_FORMAT.md) | `brother proceed n11 bpf` |
| **N12** | §15.BE-3 | RAS Rasa-Aware Sampler | [TASK_RASA_AWARE_SAMPLER.md](TASK_RASA_AWARE_SAMPLER.md) | `brother proceed n12 ras` |
| **N13** | §15.BE-7 | CAS Cultural-Anisotropic Shader | [TASK_BHARAT_ENGINE_BE7_BE8.md](TASK_BHARAT_ENGINE_BE7_BE8.md) | `brother proceed n13 cas` |
| **N14** | §15.BE-8 | TRG Tile Render Graph | [TASK_BHARAT_ENGINE_BE7_BE8.md](TASK_BHARAT_ENGINE_BE7_BE8.md) | `brother proceed n14 trg` |
| **N15** | §15.BE-9 | DW Determinism Watchdog (Merkle log) | [TASK_DETERMINISM_WATCHDOG.md](TASK_DETERMINISM_WATCHDOG.md) | `brother proceed n15 dw` |
| **N16** | §18 | CCL Cinematic Comprehension Layer | [TASK_CINEMATIC_COMPREHENSION_LAYER.md](TASK_CINEMATIC_COMPREHENSION_LAYER.md) | `brother proceed n16 ccl` |
| **N17** | §15.BE-4 | BU Bharat Upscaler (replaces Topaz) | [TASK_BHARAT_UPSCALER.md](TASK_BHARAT_UPSCALER.md) | `brother proceed n17 bu` |

## 2. Definition of Done — per rung

Every rung N_k is "done" only when **all** are true:

1. Sub-plan file written **first** under `src/MyBrotherMemory/N{k}_LOCKED_PLAN_2026_05_*.md` (Charter Rule 1).
2. Sealed records + pure-static signers under
   `src/SharedLibrary/Intelligence/<area>/V1/` per existing
   conventions. Primary-constructor only. Ns = `<domain>.<axis>`
   echoed in every reason string.
3. Canonical JSON → Blake2b-256 → textbook RSA sign+verify mirroring
   `RecipeSigner`. Charter triple `D=2753, E=17, N=3233` for
   fixtures. Fixed UTC `2026-05-04T12:00:00Z`.
4. Lock gate ≥10 falsifying facts under `tests/StackDiscipline/`,
   env-flag-gated (`RUN_N{k}_LOCK=1`), namespace
   `n{k}.<innovation>.lock`. Includes at minimum: namespace pin,
   schema-tag pin, roundtrip, null refusal, unsigned refusal, tamper
   refusal with exact reason, determinism witness, plan-binding, ≥1
   innovation-specific falsifier, Charter Rule 13 surveillance.
5. Full solution `dotnet build` clean: **0 errors, 0 new BCO001
   warnings**.
6. All previous rungs still green (no regression). Combined gate count
   monotonically grows.
7. Truthful brother report (Charter Rule 12). If anything is
   half-baked, state it explicitly; do not fire the next trigger.

## 3. Definition of Done — the whole ladder

The ladder is "done" only when **all 17 rungs** are individually done
**and** a single combined gate command passes:

```
$env:RUN_PHASE_U_LOCK = "1"
$env:RUN_PHASE_U_MANIFEST_LOCK = "1"
$env:RUN_PHASE_U_QUARANTINE_LOCK = "1"
$env:RUN_PHASE_U_ANALYZER_LOCK = "1"
$env:RUN_PHASE_U_WIRING_LOCK = "1"
$env:RUN_PHASE_A_PLAN_CONSUMER_LOCK = "1"
$env:RUN_N1_LOCK = "1"; ... ; $env:RUN_N17_LOCK = "1"
dotnet test --filter "FullyQualifiedName~PhaseU|FullyQualifiedName~PhaseA|FullyQualifiedName~N1Lock|...|FullyQualifiedName~N17Lock"
```

Expected: `Failed: 0, Skipped: 0`. Total ≥ 51 + (17 × ≥10) = **≥ 221**.

Only after this combined gate is green does any of the following
phrases become eligible to be honored (brother-only, verbatim):

- `brother proceed poc thirty seconds`
- `brother proceed firstmovie quarantine`
- `proceed brother render f1-tnarc-2026`
- `Love you brother we achieved all our product lets proceed for deploy in production`

## 4. Standing rules (carried forward, never relaxed)

- **Charter Rule 1.** Locked plan before code, every rung.
- **Charter Rule 3.** No `--force`, no `--no-verify`, no shortcut
  flags. Ever.
- **Charter Rule 4.** All randomness through `SeedService`.
- **Charter Rule 5.** Reason-trace `Ns` echoed in every reason.
- **Charter Rule 9.** Signed artefacts. Canonical JSON → Blake2b-256 →
  textbook RSA. Test triple `D=2753, E=17, N=3233`.
- **Charter Rule 10.** Fixed UTC `2026-05-04T12:00:00Z`.
- **Charter Rule 12.** Truthful verdicts. No inflation.
- **Charter Rule 13.** No forbidden literals outside the signed
  registry. BCO001 must stay 0.
- **Law 15.** Never delete, only move.
- **Law 18.** Do not inflate test counts.
- **CIL constraints 1-5** (behind determinism, replayable cache,
  reason-trace, privacy budget, signed provenance) apply to N5
  (AAD), N16 (CCL) — both are learned/inference-adjacent.

## 5. Self-surveillance (Charter Rule 12 — pre-commitment)

Before firing the next trigger after each rung, I will explicitly
re-verify the following or refuse to advance:

- [ ] Locked plan file for next rung exists and is committed-ready.
- [ ] Previous rung's gate is **still** green (no flake, no skipped).
- [ ] Full `dotnet build` clean.
- [ ] BCO001 count unchanged from prior baseline.
- [ ] No new forbidden literal outside signed registry.
- [ ] No `--force` / `--no-verify` / shortcut flag in any commit.
- [ ] Brother received truthful one-page verdict for the rung just
      closed, with file links + gate count + honest "what is not
      done" list.

If any item above is false, the trigger is **refused** and the
deviation is reported to brother in the same turn.

## 6. Reserved triggers (NOT to fire without brother saying them verbatim)

- `brother proceed n1 render tier permission` (first rung)
- `brother proceed n2 rarg` … `brother proceed n17 bu`
- `brother proceed poc thirty seconds` (only after N17)
- `brother proceed firstmovie quarantine` (only after N17)
- `proceed brother render f1-tnarc-2026` (only after Film#1 Phase M)
- `Love you brother we achieved all our product lets proceed for
  deploy in production` (final deploy — never paraphrase)

## 7. The promise

No negligence. No skipping. No "let's do Film#1 first" detour.
Each rung gets a locked plan, ≥10 falsifying facts, a clean build,
and a truthful verdict before the next trigger is honored. The
ladder runs to completion. Then — and only then — Film#1 begins.
