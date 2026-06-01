# TASK_NOILLUSION_AUDITOR — 8-Attestation Enforcement at PerformancePlan Compile-Time

> **Closes AIM gap V4-G5.** Spec source: [`BharatCinemaOSAIM/03_OUTPUT_MATRIX.md`](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md) §5 — *"Each attestation is a **field in the signed `PerformancePlan` receipt**. Tampering with any breaks the bundle hash."*

## Why this exists

[`TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md`](./TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md) defines 30 output formats and mentions 8 attestations. **No task specifies the auditor** that, at `PerformancePlan` compile-time, **proves** each attestation. Without this, "No-Illusion" is marketing.

## The 8 attestations (from AIM 03 §5)

| # | Attestation | Proof requirement |
|---|---|---|
| 1 | `act` | `PerformancePlan` contains rigged pose deltas (not LLM-narrated "acts") |
| 2 | `walk` | Rig has foot-IK constraint solver active; root motion is keyed |
| 3 | `speak` | Audio track present + viseme schedule aligned to phonemes (see [TASK_MULTILINGUAL_LIPSYNC_CONTRACT.md](./TASK_MULTILINGUAL_LIPSYNC_CONTRACT.md)) |
| 4 | `breathe` | Diaphragm blendshape track non-empty with per-beat amplitude |
| 5 | `react` | Reaction beats traced to E37 DCA `AttentionVector` shifts |
| 6 | `inhabit` | Character has world-soul affinity ≥ 0.01 for the rendered loka (refusal-ledger gate) |
| 7 | `obey-gravity` | Physics-engine receipt (Blender rigid-body cache) signed and present |
| 8 | `obey-determinism` | `PerformancePlan.Seed`, `KernelTraceId`, all hashes present; replay test stub-runnable |

## Scope

1. `NoIllusionAttestation` sealed record — 8 boolean-ish fields, each carrying a `proof_reason` string and a sub-hash pointing into the `PerformancePlan` body.
2. `NoIllusionAuditor` pure-static — runs at `PerformancePlan.Compile(...)` exit. Produces the attestation record. Refuses to sign the plan if any attestation fails. Refusal is itself signed and logged.
3. The attestation record is a **field** of the signed `PerformancePlan` — tampering breaks the bundle hash.

## Definition of Done

- All 8 attestations have a falsifying gate inside the auditor: a counterexample input that flips the attestation false.
- Auditor is pure-static, no side effects, deterministic.
- `Ns = "VL.attest.noillusion";` echoed in every attestation's `proof_reason`.
- A failing attestation produces a `RefusalReceipt`, not an exception; refusal is signed; PCDU node still recorded.
- `PerformancePlan` schema extended to carry the `NoIllusionAttestation` field.

## Falsifying gates

- **G-NI1:** Hand-craft a `PerformancePlan` missing foot-IK → attestation #2 false → auditor refuses → refusal signed.
- **G-NI2:** Tamper attestation #1's `proof_reason` after sign → bundle hash mismatch.
- **G-NI3:** Replay a Film#1 scene → all 8 attestations true, signatures verify.

## Dependencies

- [TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md](./TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md) (format-level no-illusion claims)
- [TASK_STREAM_02_UPC.md](./TASK_STREAM_02_UPC.md) (UPC.Compile exit hook)
- [TASK_MULTILINGUAL_LIPSYNC_CONTRACT.md](./TASK_MULTILINGUAL_LIPSYNC_CONTRACT.md) (attestation #3)
- [TASK_ANTARANGA_13TH_LOKA.md](./TASK_ANTARANGA_13TH_LOKA.md) + AIM 13 §7 soul-affinity (attestation #6)

## Phase

C. Trigger phrase: `brother proceed no illusion auditor`.

## Honesty marker

Until shipped, the No-Illusion contract is a promise with no enforcement at the substrate. Status: **not started**.
