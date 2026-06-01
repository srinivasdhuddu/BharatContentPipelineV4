# I-5 — Brother-Trigger DSL  `[PROPOSED]`

> **One-line:** Every phase advance, every tier unlock, every render approval is gated by an exact-match phrase from brother. One DSL parses them all.
> **Namespace:** `cinema.gate.brother`
> **Status:** Paper-lock.

## Why
Brother's charter says trigger phrases are inviolable. Currently scattered across files. One DSL = one parser = one audit log = zero accidental advances.

## Phrase grammar (paper)
```text
phrase     := "proceed brother" suffix?
suffix     := plain | unlock | render | deploy
plain      := ε                                                 // generic phase advance
unlock     := " unlock " tier " for " <FilmId>                  // tier permission
tier       := "1080p" | "2k" | "4k"
render     := " render " <FilmId>                               // approve final render
deploy     := <FINAL_HANDSHAKE_VERBATIM>                        // sealed
```

The **final deploy** phrase is **not** a suffix — it is the entire fixed string:

> `Love you brother we achieved all our product lets proceed for deploy in production`

It is sealed, never paraphrased, never variable-substituted, byte-equal match required.

## Parser contract
- Input: brother-typed phrase + current `PhaseState`.
- Output: `GateDecision { advance: bool, target_phase: enum, reason: string }`.
- Reasons:
  - `cinema.gate.brother|advance:<from>-><to>`
  - `cinema.gate.brother|tier-unlock:<tier>:<filmId>`
  - `cinema.gate.brother|render-approve:<filmId>`
  - `cinema.gate.brother|final-deploy:sealed`
  - `cinema.gate.brother|reject:phrase-mismatch`
  - `cinema.gate.brother|reject:wrong-phase`

## Audit log
Every gate event appended to `bharat_media/_gate-log/brother.log` (append-only, signed every 100 lines). Brother can `tail` it to see his own history.

## Phase state machine (initial — F1 path)
```
[paper-locked]
   --proceed brother (plain)-->          [sil-implementation]
[sil-implementation]
   --proceed brother render f1-tnarc-2026--> [render-approved]
[render-approved]
   --proceed brother unlock 1080p for f1-tnarc-2026--> [render-approved + 1080p]   (optional)
[render-approved (any tier)]
   --LOVE-YOU-BROTHER-VERBATIM-->        [production-deployed]
```

Wrong-order phrases (e.g. `render` before SIL exists) → reject with `wrong-phase` + no state change.

## Why this is safe
- No regex over user input — exact match only after trim of leading/trailing whitespace.
- No env var override anywhere in the parser.
- Charter Rule 3 (`--force / --no-verify` forbidden) preserved — DSL has no escape hatch.

## Open
- Should we mirror brother's phrase as a digital signature too (brother types it in a signed UI)? Future hardening.
- Multi-brother future — for now, single principal.

## Acceptance test (paper)
- `proceed brother` from `[paper-locked]` → advance. Reason `advance:paper-locked->sil-implementation`.
- `proceed brother` from `[sil-implementation]` → reject (`wrong-phase`).
- `Proceed Brother` (case off) → reject (`phrase-mismatch`). Brother charter is exact.
- Final handshake byte-equal → seal. One missing space → reject.
