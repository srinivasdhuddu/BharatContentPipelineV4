# I-2 — Telugu Poetry-Prose Narrator DSL  `[PROPOSED]`

> **One-line:** A small DSL that turns English emotional beats into Telugu poetry-prose narrator lines, deterministically.
> **Namespace:** `cinema.lang.te.poetry`
> **Status:** Paper-lock.

## Why
Film #1 lives or dies on the narrator. Telugu poetry-prose has its own meter, alliteration, breath. A pure LLM call is non-deterministic and breaks Charter Rule 4. We need replayable cadence.

## What — DSL shape (paper)
```text
beat:
  scene: rameswaram-causeway-sunrise
  emotion: awe + smallness + belonging
  visual_anchor: ethan-silhouette-sun-emerging
  duration_hint_s: 12
  cadence: classical-8-syllable-line  # one of: free | classical-8 | dwipada | utpalamala
  forbid: english-loanwords, modern-slang
```
Compiler output:
```text
narrator_line_te: "ఎల్లలు లేని ఈ నేల... శ్వాసలో నిలిచిన నిత్యం"
syllables: 8 + 8
breath_marks: [4, 12]
voice_seed: 91823477
duration_predicted_s: 11.6
reason: cinema.lang.te.poetry|classical-8:rameswaram-causeway-sunrise
```

## Determinism contract
- LLM call wrapped by `SeedService` — same beat + same seed → same Telugu line.
- Inference cache keyed on `(beat-canonical-hash, modelVersion.weightsHash, seed)`.
- Counterfactual: 3 alternate lines also returned, brother can pick (manual override stored back to disk for replay).

## Voice integration
- DSL output feeds I-3 (nativity voice router) which picks the Telugu narrator voice.
- Breath marks drive lip-sync / pause beats.

## Open
- Telugu LLM choice — Llama-3.1-Indic / Sarvam / Krutrim / IndicBART? Brother to decide.
- Public-domain corpus for Carnatic-flavored vocabulary (Annamayya, Tyagaraja) — license check.
- Should DSL also output Sanskrit anchor word per line for thematic threading?

## Acceptance test (paper)
- Same beat, same seed → byte-identical Telugu line + same blake2b hash.
- Change emotion only → different line, but cadence preserved.
- Forbid list violated → compiler refuses with reason `cinema.lang.te.poetry|forbid-violation:<word>`.
