# N6 LOCKED PLAN — BSE Conductor Contract (2026-05-24)

> Rung **N6** of `PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md`.
> Trigger fired (verbatim, brother): `brother proceed n6 bse conductor`.
> Source: AIM **§17 Bharat Score Engine** of
> `BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md` and the
> engineering brief `src/MyBrotherMemory/TASK_BHARAT_SCORE_ENGINE.md`.

## What §17 says, exactly

> *"Cinematic background score is **not** a music-generation problem.
> It is a **scene-coupled control problem**."*
> *"Pure-static conductor → BseScoreBundle (signed). It is not a
> music generator. It is a cinematic conductor."*
> *"Same seed + same scene + same TasteVector → byte-identical score.
> Suno/Udio are non-replayable by design."*

The TASK doc lists 6 falsifying gates (G-BSE1..G-BSE6). N6 ships the
**contract layer** that makes those gates expressible: a signed
rasa→raga grammar, a deterministic conductor producing a signed
ScoreBundle hash-bound to (grammar, taste, attention, beats, scene,
seed), and a gate enforcing the structural invariants.

**Out of scope for N6 (honest deferral):**
- Physical waveguide instrument bank (audio render → later rung).
- Consultant-locked 30-raga pakad / forbidden-transitions table
  (TASK calls this the "real bottleneck"; v0 ships an 8-rasa seed
  grammar with vadi + permitted-note-set only).
- Gamak ornamentation, microtonal drift, tonic-shift policy.
- E37 DCA / E43 NES live producers (we accept their hashes as inputs).
- Orchestrator wiring.

## Five hard alignments (must hold)

1. **Rasa-axis alignment with N5.** N5 froze 8 canonical axes:
   `adbhuta, bhayanaka, bibhatsa, hasya, karuna, raudra, shanta,
   shringara` (ordinal-sorted). N6 grammar MUST cover exactly these
   8 — no `vira`, no additions. Otherwise N5's `AadTasteVector`
   cannot feed N6's conductor.
2. **Charter Rule 13: no `pixel`/`video`/`frame` on audit surfaces.**
   Time is in **ticks (ms)**: `StartTickMilli`, `DurationMilli`,
   `BeatTicksMilliCsv`, etc. Forbidden words on the TASK doc
   (`FrameIndex`, `StartFrame`, `DurationFrames`) **must not appear**
   on any record property of grammar / bundle.
3. **Law-15 additive.** New namespace
   `SharedLibrary.Intelligence.Bse.V1.Conductor`. Nothing in
   `Intelligence/Aad/**` or any prior namespace is modified.
4. **NES signer pattern.** Same canonical-JSON → Blake2b-256 →
   BigInteger mod N → RsaModularSign pattern used through N1..N5.
   Charter triple `D=2753, E=17, N=3233` for fixtures.
5. **Single family audit signal.**
   `cinema.bse.conductor|score-violation` is the *only* signal the
   orchestrator listens for from the BSE subsystem.

## Sub-steps (in order)

| Step | File | Purpose |
|---|---|---|
| N6.1 | `RasaRagaGrammar.cs` | Sealed record carrying the brother-locked canonical body JSON + Blake2b hash + signature. SchemaTag `cinema.bse.grammar.v1`. |
| N6.2 | `RasaRagaGrammarSigner.cs` | Assemble / Sign / Verify; Ns `cinema.bse.grammar`. Constant `CanonicalBodyV0` covers all 8 N5 rasa axes. |
| N6.3 | `BseScoreBundle.cs` | Sealed record. Properties: SceneNodeId, TasteHashBlake2b, AttentionHashBlake2b, BeatsHashBlake2b, GrammarHashBlake2b, Seed, DominantRasa, RagaUsed, TalaUsed, TempoBpm, ScoreEventsCanonicalCsv (semicolon-delimited `tickMilli:semitone:role:durMilli`), BundleHashBlake2b, SignatureHex. SchemaTag `cinema.bse.score.v1`. |
| N6.4 | `BseScoreBundleSigner.cs` | NES Assemble / Sign / Verify; Ns `cinema.bse.score`. Validates score-events CSV grammar at Assemble time. |
| N6.5 | `BseConductor.cs` | `Ns = "cinema.bse.conductor"`. `Compose(grammar, taste, attentionHash, beatTicksMilliCsv, beatsHash, sceneNodeId, seed) → unsigned BseScoreBundle`. Closed-form: dominant rasa from `taste.RasaWeightsCsv` argmax (ordinal tiebreak), grammar lookup gives raga+tala+bpm+vadi+noteSet, for each beat tick emit a **vadi-hit** event, between beats emit ≤4 passage notes via seed-keyed Blake2b walk over the raga's note-set. |
| N6.6 | `BseConductorGate.cs` | `Ns = "cinema.bse.conductor.gate"`. Family signal `cinema.bse.conductor|score-violation`. Eight rules: grammar verify, taste verify, bundle verify, grammar-hash bind, taste-hash bind, attention-hash bind, beats-hash bind, raga matches grammar's primary-for-dominant-rasa, every beat tick has a vadi-hit event at the exact tick. |
| N6.7 | `tests/StackDiscipline/BseConductorLockGate.cs` | 12 facts G-N6-1..G-N6-12 under env `RUN_N6_LOCK=1`, Ns `n6.bse.conductor.lock`. |

## 12 falsifying contracts (G-N6-1..G-N6-12)

| ID | What it falsifies |
|---|---|
| G-N6-1 | Pins: namespaces, schema tags, env flag, 8-axis rasa set covered. |
| G-N6-2 | `RasaRagaGrammarSigner` sign+verify roundtrip green. |
| G-N6-3 | `BseScoreBundleSigner` sign+verify roundtrip green on a hand-built bundle. |
| G-N6-4 | `Compose` produces a sig-verifiable bundle byte-bound to grammar/taste/attention/beats hashes; SceneNodeId + Seed preserved. |
| G-N6-5 | Determinism: same `(grammar, taste, attentionHash, beatsCsv, beatsHash, scene, seed)` twice → byte-identical `BundleHashBlake2b` and `SignatureHex`. |
| G-N6-6 | Counterfactual rasa: flip dominant rasa karuna→raudra → emitted `RagaUsed` differs (`Bhairavi`→`Adana`); bundle hash differs. |
| G-N6-7 | **Beat alignment (G-BSE2 contract):** every beat tick in `BeatTicksMilliCsv` has a `ScoreEvent` whose `StartTickMilli == beatTick` AND `Role == "vadi"` AND `Semitone == grammar.VadiSemiFor(raga)`. |
| G-N6-8 | Gate REFUSES tampered grammar (`score-violation`). |
| G-N6-9 | Gate REFUSES tampered bundle (`score-violation`). |
| G-N6-10 | Gate REFUSES bundle whose `RagaUsed` is not the grammar's primary raga for its `DominantRasa` (`score-violation`). |
| G-N6-11 | Gate REFUSES bundle bound to a DIFFERENT beats hash (`score-violation`). |
| G-N6-12 | Charter Rule 13: no `pixel`/`video`/`frame` substrings on any public property of `RasaRagaGrammar`, `BseScoreBundle`. |

## Done = all of:

- 12/12 G-N6 green under `RUN_N6_LOCK=1`.
- Combined StackDiscipline regression with 12 env flags
  (PhaseU 5 + PhaseA 1 + N1..N6) → **329 passed / 0 failed**
  (was 317 after N5; +12).
- Full solution `dotnet build BharatContentPipelineV3.slnx` → 0
  errors, 0 BCO001 delta.

## Honest "NOT done" (verdict marker, must be repeated)

- Real consultant-locked 30-raga pakad / forbidden-transitions table.
- Physical-waveguide instrument bank (no audio yet — score only).
- Gamak / tonic-shift / microtonal-drift policy.
- E37 DCA + E43 NES producer integration.
- Orchestrator switchover.

## Verdict template

```
N6 SHIPPED — BSE Conductor Contract.
Files:  <links>
Gate:   12/12 G-N6 green, env RUN_N6_LOCK=1.
Regression: PhaseU 39 + PhaseA 12 + N1..N6 = 6×12 → 329 total.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": <list above>.
Next reserved trigger: `brother proceed n7 ccl verifier`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N6 — BSE Conductor Contract
- Substrate folder: `src/SharedLibrary/Intelligence/Bse/V1/Conductor/`
- Lock-gate file: `tests/StackDiscipline/BseConductorLockGate.cs`
- Env flag: `RUN_N6_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
