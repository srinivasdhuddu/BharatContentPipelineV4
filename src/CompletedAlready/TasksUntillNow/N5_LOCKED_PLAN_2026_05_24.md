# N5 — Autonomous Artistic Director (AAD) Contract · LOCKED 2026-05-24

> Charter Rule 1: written **before** any N5 code.

Trigger (verbatim): `brother proceed n5 aad`.

Rung N5 of
[PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md](PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md).
AIM source: §14 "Autonomous Artistic Director (AAD)" of
[10_INNOVATIONS_BEYOND_RESEARCH.md](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md):

> Pure-static, deterministic decision layer that sits above SIL and
> CIL and chooses the film's taste parameters without an
> operator-in-the-loop. Inputs: PCDU library of prior films + the
> locked Charter aesthetic preferences + the current
> `BeatProposal[]` from E43 NES. Outputs: per-scene `TasteVector`.
> Same seed → same taste. The AAD is **not** an LLM — it is a
> closed-form policy over a signed feature vector.

Full engineering work item:
[TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md](TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md).

## 0. Goal (one sentence)

Land the **contract surface** of the AAD: signed `CharterTasteAnchor`
+ signed `PriorWorkFeatureVector` + a pure-static closed-form
`AutonomousArtisticDirector.Decide(...)` that produces a signed
`AadTasteVector` deterministically bound to those inputs, and a
gate that refuses any taste vector with an operator-override or a
binding mismatch — single audit signal
`cinema.aad|director-violation`.

This is **not** the full taste model. It is the *contract layer*
the rest of N6..N17 + the future producer can plug into. The
closed-form policy used here is deliberately minimal (deterministic
Blake2b-derived) — the real taste model lands in a later rung when
PCDU history is real.

## 1. Strategy (Law 15 — additive only)

New namespace `SharedLibrary.Intelligence.Aad.V1.Director`. Nothing
existing is touched. NES sealed-records + pure-static signer + pure
static gate, all charter-triple-signed.

Three sealed audit records + one policy + one gate:

- `CharterTasteAnchor` — signed anchor (the locked Charter
  aesthetic preferences, opaque body blob hashed once).
- `PriorWorkFeatureVector` — signed feature vector aggregating
  PCDU prior-film features (opaque aggregated CSV; real extractor
  is later).
- `AadTasteVector` — signed per-scene taste output.
- `AutonomousArtisticDirector` pure-static `Decide(anchor, prior,
  beatHashBlake2b, seed)` — closed-form derivation, byte-identical
  across machines.
- `AutonomousArtisticDirectorGate.Validate(anchor, prior, taste,
  e, n)` — enforces 7 contract rules.

## 2. Sub-steps (sequential, locked)

| # | Sub-step | DoD |
|---|---|---|
| **N5.1** | `CharterTasteAnchor` sealed record + `CharterTasteAnchorSigner` pure-static. SchemaTag `cinema.aad.anchor.v1`. Ns `cinema.aad.anchor`. Fields: `Schema, AnchorBodyJson, AnchorHashBlake2b, SignatureHex`. Assemble refuses empty `AnchorBodyJson`. | sign+verify roundtrip. |
| **N5.2** | `PriorWorkFeatureVector` sealed record + `PriorWorkFeatureVectorSigner` pure-static. SchemaTag `cinema.aad.prior.v1`. Ns `cinema.aad.prior`. Fields: `Schema, FilmCount, AggregatedFeatureCsv, PriorFeatureHashBlake2b, SignatureHex`. Assemble rejects `FilmCount < 0` or empty `AggregatedFeatureCsv`. | sign+verify roundtrip. |
| **N5.3** | `AadTasteVector` sealed record. SchemaTag `cinema.aad.taste.v1`. Fields: `Schema, AnchorHashBlake2b, PriorFeatureHashBlake2b, BeatHashBlake2b, Seed, RasaWeightsCsv, FrameRhythmBiasMilli, LightingMotifTag, PaletteSkewLabMilli, VisemeRestraintBp, OperatorOverrideTag, TasteHashBlake2b, SignatureHex`. `RasaWeightsCsv` is canonical `"name1:bp,name2:bp,..."` sorted by name with bp summing to 10000. `FrameRhythmBiasMilli` is in `[-1000..1000]`. `VisemeRestraintBp` is in `[0..10000]`. `PaletteSkewLabMilli` is `"L:i,a:i,b:i"` with each int in `[-1000..1000]`. `OperatorOverrideTag` is contract-empty. | record compiles. |
| **N5.4** | `AadTasteVectorSigner` pure-static. Ns `cinema.aad.taste`. Standard NES sign/verify. Assemble validates the field invariants (rasa sum = 10000, ranges, palette format, empty `OperatorOverrideTag`). | sign+verify roundtrip. |
| **N5.5** | `AutonomousArtisticDirector` pure-static. Ns `cinema.aad.director`. `Decide(charterAnchor, priorFeature, beatHashBlake2b, seed)` → unsigned `AadTasteVector` derived **deterministically** from `Blake2b256(anchorHash || priorHash || beatHash || seed-be-bytes)`. Closed-form: derive rasa-weights distribution (8 axes, normalized to sum 10000 by largest-remainder), `FrameRhythmBiasMilli`, `LightingMotifTag` (chosen from a fixed 24-tag table), `PaletteSkewLabMilli`, `VisemeRestraintBp` — all from digest bytes. Refuses null/unsigned inputs. **No operator field is accepted.** | determinism on replay. |
| **N5.6** | `AutonomousArtisticDirectorGate.Validate(anchor, prior, taste, eExp, n)` pure-static. Ns `cinema.aad.director.gate`. Enforces seven rules: (a) anchor verifies; (b) prior verifies; (c) taste verifies; (d) `taste.AnchorHashBlake2b == anchor.AnchorHashBlake2b`; (e) `taste.PriorFeatureHashBlake2b == prior.PriorFeatureHashBlake2b`; (f) `taste.OperatorOverrideTag` empty; (g) `RasaWeightsCsv` parses to exactly 8 axes summing to 10000. Single audit signal: `cinema.aad\|director-violation`. | refusal reason exact. |
| **N5.7** | Lock gate `tests/StackDiscipline/AadDirectorLockGate.cs`. Env `RUN_N5_LOCK=1`. Ns `n5.aad.director.lock`. 12 facts G-N5-1..G-N5-12. | 12/12 green. Combined (10 prior + N5 = 11 env flags) = **317/317** (305 + 12). Full build clean, 0 BCO001 delta. |

## 3. The 12 falsifying facts

1. **G-N5-1** — namespaces + schema tags + env flag pinned.
2. **G-N5-2** — `CharterTasteAnchorSigner` sign+verify roundtrip under charter triple.
3. **G-N5-3** — `PriorWorkFeatureVectorSigner` sign+verify roundtrip.
4. **G-N5-4** — `AutonomousArtisticDirector.Decide(anchor, prior, beatHash, seed)` produces a signature-verifiable `AadTasteVector`; the vector's anchor/prior/beat hashes byte-bind to inputs; `Seed` field == input seed.
5. **G-N5-5** — Determinism: same `(anchor, prior, beatHash, seed)` invoked twice → byte-identical `TasteHashBlake2b + SignatureHex` (the "same seed → same taste" promise of §14).
6. **G-N5-6** — Counterfactual sensitivity: swapping the prior-feature vector with a different signed prior **changes** `LightingMotifTag` OR `RasaWeightsCsv` (i.e., `TasteHashBlake2b` differs).
7. **G-N5-7** — Closed-form integrity: `RasaWeightsCsv` parses to exactly 8 axes whose basis points sum to exactly 10000 (no rounding drift, largest-remainder normalisation).
8. **G-N5-8** — Gate REFUSES tampered anchor (`director-violation`).
9. **G-N5-9** — Gate REFUSES tampered taste vector (`director-violation`).
10. **G-N5-10** — Gate REFUSES taste vector bound to a DIFFERENT prior-feature (`director-violation`).
11. **G-N5-11** — Gate REFUSES taste vector with a non-empty `OperatorOverrideTag` (the §14 "no operator in the loop" contract; G-AAD3 essence at the contract layer).
12. **G-N5-12** — Charter Rule 13: no `pixel`/`video`/`frame` substrings on the `AadTasteVector`, `CharterTasteAnchor`, `PriorWorkFeatureVector` public surfaces.

## 4. Honest scoping (Law 18)

- **The taste-policy here is minimal.** It is a closed-form
  hash-derived distribution. The real, AIM-faithful policy
  (genuinely informed by PCDU prior-film features and Charter
  aesthetics in the §14 sense) is a later rung. What N5 ships is
  the **contract surface** — schemas, signer, gate, and a *real*
  deterministic decider that satisfies G-N5-4..G-N5-7.
- **PCDU history is opaque.** `PriorWorkFeatureVector.AggregatedFeatureCsv`
  is treated as an opaque blob. The real extractor (walking the
  PCDU library) is the operational follow-up.
- **No SIL / RARG / RAS wiring yet.** Consumers will adopt the
  contract in later rungs (per §14 architecture diagram).
- **G-AAD3 is partially satisfied.** N5 enforces the contract-level
  half: any taste vector with `OperatorOverrideTag != ""` is
  refused. The runtime feature-flag side (`AAD_DISALLOW_OPERATOR_OVERRIDE=true`
  at orchestrator boundary) is operator wiring, deferred.
- **G-AAD4 fully satisfied at contract layer.** Anchor tamper
  breaks anchor signature → gate refuses with `director-violation`.

## 5. Charter checklist (verify before commit)

- [ ] Sealed records, primary-ctor only.
- [ ] Pure-static signers + director + gate.
- [ ] Ns echoed in every reason; single family audit signal `director-violation`.
- [ ] Canonical JSON → Blake2b-256 → textbook RSA. Charter triple.
- [ ] No `--force`, no `--no-verify`.
- [ ] BCO001 baseline preserved (0).
- [ ] No deletion (Law 15).
- [ ] N1..N4 + Phase A + Phase U still green.

## 6. Verdict template

```
N5 SHIPPED — Autonomous Artistic Director Contract.
Files:  <links>
Gate:   12/12 G-N5, env RUN_N5_LOCK=1.
Regression: PhaseU 39, PhaseA 12, N1..N5 = 5×12 → 317 total.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": real PCDU prior-feature extractor; real
AIM-faithful taste-policy beyond hash-derived; SIL/RARG/RAS wiring;
operator-flag runtime hook.
Next reserved trigger: `brother proceed n6 bse conductor`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N5 — Autonomous Artistic Director (AAD)
- Substrate folder: `src/SharedLibrary/Intelligence/Aad/V1/Director/`
- Lock-gate file: `tests/StackDiscipline/AadDirectorLockGate.cs`
- Env flag: `RUN_N5_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
