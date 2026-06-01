# 02 — The 19 Inviolable Laws

← Back to [AIM.md](./AIM.md)

Cinema OS operates under 19 laws. Seven govern cinematic truth. Twelve govern engineering discipline. None are negotiable.

---

## Cinematic-Truth Laws (1 – 7)

### Law 1 — Motion-Native Cinema

Every non-slideshow format must contain:

- **True motion** — not Ken Burns, not zoom-pan over stills.
- **True character performance** — rigged skeletal acting, not morphs.
- **True lipsync** — phoneme-driven shape-key blending, not amplitude-flap.
- **True environment** — wind / fog / particles react to scene state.
- **True cinematic timing** — silence and escalation are computed, not edited in.
- **True VFX** — contextually triggered, not post-stamped.
- **True adaptive BGM** — emerges from world state.
- **True emotional embodiment** — the viewer believes the character felt this.

Slideshow (F0) is the **only** sanctioned cinematic illusion format. Failing any attestation forces declared downgrade to slideshow; silent degradation is forbidden.

### Law 2 — 13 × 17 = 221

Every story category × every nativity lane × every format must hold Law 1. There is no second-class citizen except intentional slideshow.

### Law 3 — One ENS drives every layer

All departments — acting, camera, lighting, sound, environment, VFX, pacing — read from the same Emotional Nervous System (ENS) tensor. No drift between departments. Cross-department disagreement is a contract violation.

### Law 4 — PerformancePlan IR is the only render contract

Render legs A1–A5 never receive free-form input. They consume `PerformancePlan` produced by the Unified Performance Compiler (UPC). Direct prompts to any render leg are forbidden.

### Law 5 — Reflective critique before finalisation

The Reflective Runtime observes the candidate output and may force regeneration. No artefact ships without passing reflection.

### Law 6 — Music IP wholly owned

Procedural synthesis via JUCE / SuperCollider / Pure Data / Faust / STK / FluidSynth (open-license banks only). **No SaaS music generators. No copyrighted training data without provable provenance.**

### Law 7 — Persistent narrative state

Characters, worlds, relationships, and memory residue persist across sessions. A scene rendered today knows what happened in a scene rendered last week if they share a world.

---

## Charter-Discipline Laws (8 – 19)

### Law 8 — Locked plan first

No code without a numbered phase plan that specifies goal, stages, Definition of Done, and Playwright/test gate. Committed before work begins.

### Law 9 — Trigger phrases only

Phase transitions happen on user-supplied **exact** phrases. Paraphrase is not authorisation. See [07_DISCIPLINE.md](./07_DISCIPLINE.md).

### Law 10 — No shortcut flags

No `--force`. No `--no-verify`. No bypass of safety checks. Ever.

### Law 11 — Determinism contract

All randomness flows through a `SeedService` (or equivalent). Cross-component calls carry `JobId + StageId + Seed + KernelTraceId`.

### Law 12 — Reason-trace echo

Every primitive owns a `private const string Ns = "<domain>.<axis>"` and echoes that namespace in every Reason string and exception message. Cross-component reason chains let any failure trace back through the runtime layer it broke in.

### Law 13 — Sealed records, primary-ctors only

Records are sealed and use primary constructors. No body validators inside record positional constructors.

### Law 14 — Pure stateless static kernels

Kernel primitives are pure stateless static classes. No mutable singletons in the kernel.

### Law 15 — Playwright gate per phase

Each phase ends with a Playwright gate that is environment-flag-gated (e.g. `RUN_INNOVATION_LOCK=1`). A phase that has no passing Playwright is not done.

### Law 16 — Signed artefacts

Canonical JSON → Blake2b-256 → textbook RSA sign + verify mirroring `RecipeSigner`. Fixture RSA triple: `D=2753, E=17, N=3233`.

### Law 17 — Default fixed UTC for fixtures

`2026-05-04T12:00:00Z` (or per-phase locked value). Determinism requires a frozen clock in tests.

### Law 18 — Truthful verdicts

Never inflate. If a layer is fake-only or missing (no real Blender, no cognitive layer yet), state it explicitly. The Status enum on signed artefacts must reveal the honest path.

### Law 19 — Lock-Practice Charter applies

The Innovation-Lock charter (trigger phrases, signed Playwright artefacts, no `--force`, fixed UTC, RSA triple, locked plan, Ns echoed, sealed records + pure static classes) is **inviolable** for every Cinema OS phase, not just the initial ones.

---

## Why these 19 are non-negotiable

Each law closes a known failure mode:

| Law | Failure it prevents |
|---|---|
| 1 | Image-motion fakery passing as cinema |
| 2 | Nativity lanes becoming dubbed copies of an English master |
| 3 | Department drift (camera says fear, score says joy) |
| 4 | Renderers being prompted around the compiler |
| 5 | Bad output shipping because no one looked |
| 6 | IP poisoning the music path |
| 7 | Scenes without memory of what came before |
| 8 | Drift-by-improvisation |
| 9 | Accidental phase advances |
| 10 | Hidden bypasses turning red gates green |
| 11 | Non-replayable output |
| 12 | Untraceable failures |
| 13 | Mutable state corrupting records |
| 14 | Hidden state in "kernel" code |
| 15 | Untested phases declared done |
| 16 | Tampering surviving verification |
| 17 | Fixtures drifting with wall-clock |
| 18 | Receipts lying about what was rendered |
| 19 | Discipline eroding by precedent |

Together they make the difference between **a deterministic, signed, falsifiable cinematic OS** and **another generator with marketing**.
