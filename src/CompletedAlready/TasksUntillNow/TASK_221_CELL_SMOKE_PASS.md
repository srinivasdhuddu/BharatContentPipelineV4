# TASK — 221-Cell Smoke Pass · Phase F G5 exhaustive gate

| Field | Value |
|---|---|
| Source | [`../../BharatCinemaOSAIM/18_FALSIFIABLE_GATES.md`](../../BharatCinemaOSAIM/18_FALSIFIABLE_GATES.md) §6 (G5) + [`../../BharatCinemaOSAIM/09_ROADMAP.md`](../../BharatCinemaOSAIM/09_ROADMAP.md) Phase F gate |
| Created | 2026-05-23 night (V6n audit) — Phase F exhaustive gate had no discrete TASK |
| Phase | **F** — closing gate of Roadmap A (cinematic engine build-out) |
| % complete | **0 %** — framework shipped (Cell + Bundle + Receipt + Aggregate + Runner per `11_REMAINING_WORK.md` §1), exhaustive 221-cell pass not yet run |
| Trigger phrase | *not yet specified* — Phase F triggers TBD by brother per `09_ROADMAP.md` |
| Env flag | `RUN_PHASE_F_221_SMOKE=1` |

## Goal

Run all **221 cells** (13 story categories × 17 nativity lanes)
end-to-end through the cinema OS pipeline, signing all 8 No-Illusion
attestations per cell, and producing a single signed aggregate receipt
proving every (story, nativity) pair is a first-class first-rate
cinematic embodiment — not a translation of a master.

This is the closing gate of Roadmap A. Without this gate green, the
"221 universal cells" claim made in
[`03_OUTPUT_MATRIX.md`](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md)
remains framework-shipped but exhaustive-pass-pending.

## Primitives

- `Matrix221Runner` (already shipped per `08_HONEST_STATE.md` §2).
- `Cell + Bundle + Receipt + Aggregate` records (already shipped).
- New: `Matrix221ExhaustiveRun` sealed record carrying 221 cell-receipts
  + aggregate hash + signed verdict; Ns `cinema.matrix.221.exhaustive`.
- New: 221 fixture inputs covering every (story T1..T13 × nativity
  N01..N17) pair, signed.
- New: aggregate gate — `Phase221ExhaustiveLockGate` env
  `RUN_PHASE_F_221_SMOKE=1`.

## Definition of Done

- 221 cells run end-to-end (no skips).
- Per-cell 8 No-Illusion attestations all signed.
- Cross-nativity IdentityHash claim verified across all 17 lanes per
  Stream-3-relevant character set (PCDU claim #11).
- Aggregate receipt signed; cell-ordering deterministic.
- Total runtime within T720 budget envelope per
  [`16_QUALITY_BUDGET_INNOVATION.md`](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md).

## Falsifying gates (G-PHASE-F-221-1..5)

1. **G-PHASE-F-221-1** — 221 cells produce 221 distinct, signed cell-receipts.
2. **G-PHASE-F-221-2** — Aggregate hash byte-identical across replays.
3. **G-PHASE-F-221-3** — Tamper any cell-receipt → aggregate signature breaks.
4. **G-PHASE-F-221-4** — Cross-nativity IdentityHash byte-identical across
   all 17 lanes for the canonical character roster (PCDU claim #11
   exhaustive form).
5. **G-PHASE-F-221-5** — Total wall-clock within T720 budget envelope;
   per-cell ceiling enforced.

## Dependencies

- Phase U complete (universal cast registry — without it the 221 cells
  cannot prove "first-class universal", they would prove "Krishna-Arjuna
  re-skinned 17 times").
- Phase A consumer wired (Stream 2's last 15 %).
- Phase D + E shipped (acoustic + reflective; cells must render with
  cinematic-grade audio + critique).
- PCDU 12-claim ledger built (claim 11 dependency).

## Phase ordering

Closing gate of Roadmap A. After Phase E ships and PCDU ledger is built,
brother triggers this gate to seal the cinematic engine.
