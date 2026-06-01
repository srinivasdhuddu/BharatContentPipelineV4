# TASK_MULTILINGUAL_LIPSYNC_CONTRACT — Cross-Nativity Viseme Determinism

> **Closes AIM gap V4-G6.** Spec source: [`BharatCinemaOSAIM/03_OUTPUT_MATRIX.md`](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md) §7 — *"A character (e.g. Krishna) rendered in T7 Telugu and T7 Hindi must terminate at the **same** `Character.NodeId` in the PCDU content-addressed DAG."*

## Why this exists

A single recorded performance must be subtitled / re-voiced in 17 nativities. The challenge: phoneme `/t͡ʃ/` may use different mouth shapes across language voice-DNAs. Today no task owns the **cross-language viseme alignment contract** that keeps `Character.NodeId` invariant while letting the audible voice change.

## Scope

1. `VisemeId` enum — language-independent (rooted in IPA + Bharatanatyam mouth-mudra reference set). ~40 canonical visemes.
2. `PhonemeToVisemeMap` — sealed record per `VoiceDnaHash`. Maps language-specific phonemes → canonical `VisemeId`. Signed.
3. `MultilingualLipsyncSchedule` sealed record — `IReadOnlyList<(double t, VisemeId v, double duration_ms)>`. **Language-invariant**: same schedule applies to all language renders of the same beat.
4. `LipsyncScheduler` pure-static — input: `BeatId`, `VoiceDnaHash[]` (one per nativity), output: `MultilingualLipsyncSchedule` (single schedule shared across all nativities) + per-language audio-track timings.
5. PCDU constraint: the `MultilingualLipsyncSchedule.Hash` is a field on the `Character.NodeId` derivation inputs — so two renders of Krishna in T7-Telugu vs T7-Hindi using the same schedule produce **the same** PCDU node.

## Definition of Done

- All types sealed primary-constructor records.
- Scheduler deterministic — same `BeatId` + same `VoiceDnaHash[]` → byte-identical schedule.
- `Ns = "VL.lipsync.multilingual";` echoed in every `Reason`.
- 5-nativity test: Krishna in T7-Telugu, T7-Hindi, T7-Tamil, T7-Bengali, T7-Marathi → same `Character.NodeId`, same schedule, 5 different audio tracks.
- Schedule hash present in `PerformancePlan` and consumed by [TASK_NOILLUSION_AUDITOR.md](./TASK_NOILLUSION_AUDITOR.md) attestation #3.

## Falsifying gates

- **G-LS1:** Cross-language node-identity test: 5 nativities, 1 character → 1 `Character.NodeId`.
- **G-LS2:** Schedule determinism: same input → byte-identical schedule across 1000 runs.
- **G-LS3:** Tamper one entry in `PhonemeToVisemeMap` after sign → signature verification fails.
- **G-LS4:** No-Illusion attestation #3 (`speak`) passes for all 5 nativity renders.

## Dependencies

- [TASK_STREAM_06_ACOUSTIC.md](./TASK_STREAM_06_ACOUSTIC.md) (voice DNA, phoneme sets)
- [TASK_CHARACTERKIT_ASSEMBLY.md](./TASK_CHARACTERKIT_ASSEMBLY.md) (CharacterKit consumes schedule hash)
- [TASK_NOILLUSION_AUDITOR.md](./TASK_NOILLUSION_AUDITOR.md) (attestation #3 consumer)
- [TASK_PCDU_12_CLAIMS_LEDGER.md](./TASK_PCDU_12_CLAIMS_LEDGER.md) (claim #11 falsifying gate)

## Phase

D-E. Trigger phrase: `brother proceed multilingual lipsync`.

## Honesty marker

Without this, the cross-nativity identity claim is undefended on the speech axis. Status: **not started**.
