# TASK_BHARAT_SCORE_ENGINE (BSE — BE-10)

> **Brother's directive (2026-05-22 night):** *"your BGM work I played and its horrible and waste of time I thought. Need real market intelligence for cinematic background narrations its really needed."*
> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) (BE-10) + [`10_INNOVATIONS_BEYOND_RESEARCH.md` §17](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md).

## Why this exists — and why the prior BGM work failed

The prior BGM work failed because it treated cinematic score as a **music-generation problem**: pick a sample / pick a mood-tagged track / cross-fade. That approach has three structural defects:

1. **Scene-blind** — the audio knows nothing about which character is on screen, where attention is, or what rasa the scene is delivering. A sample library cannot couple to those signals.
2. **Beat-blind** — a film score must hit on cuts, breaths, gestures (the Bharatanatyam `sama` beat lands on the foot strike). Sample libraries cannot.
3. **Unreplayable** — same scene rendered twice gets two different scores. PCDU receipts cannot bind to that.

BSE is a **scene-coupled control system** that emits a deterministic, signed, reason-traced score, then renders that score through physical instrument models. **It is not a music generator. It is a cinematic conductor.**

## Architecture

```
                AAD.TasteVector  (rasa weights, palette, rhythm bias)
                E37.AttentionVector  (per-frame attention well coordinates)
                E43.BeatProposal[]   (narrative beat structure: rise/turn/fall)
                Scene.NodeId, Seed   (deterministic anchors)
                       │
                       ▼
            ┌──────────────────────────────────┐
            │   BseConductor  (pure-static)    │
            │  - rasa→raga grammar selector    │
            │  - tala (rhythmic cycle) chooser │
            │  - voice-leading (note-to-note)  │
            │  - cue-point alignment to beats  │
            └────────────────┬─────────────────┘
                             │
                             ▼
                 BseScoreBundle  (signed)
                    └─── ScoreEvent[]
                         (instrument_id, midi_pitch, start_t, dur_t,
                          velocity, gamak_id, rasa_weight, reason)
                             │
                             ▼
            ┌──────────────────────────────────┐
            │  BseInstrumentBank  (BE-10b)     │
            │   digital waveguide synthesis    │
            │   (sitar, bansuri, veena,        │
            │    mridangam, tabla, tanpura)    │
            └────────────────┬─────────────────┘
                             │
                             ▼
                  BseAudioBundle  (signed PCM)
                             │
                             ▼
                  mixed with BAL room acoustics
```

## Scope

### 1. The Rasa→Raga grammar (closed-form, brother-locked)

A signed JSON file `src/MyBrotherMemory/bse-v0/rasa-raga-grammar.json` specifying:

| Rasa | Primary raga | Secondary | Tala cycles | Tempo (BPM) | Tonic-shift policy |
|---|---|---|---|---|---|
| Shringara (love) | Yaman | Khamaj, Bihag | Teentaal 16 / Rupak 7 | 60-72 | None |
| Hasya (mirth) | Khamaj | Desh | Keherwa 8 | 90-120 | +2 semitones on punch |
| Karuna (compassion) | Bhairavi | Bageshri | Jhaptaal 10 | 40-55 | –2 on sob |
| Rudra (wrath) | Adana | Darbari Kanada | Dhrupad Chautaal 12 | 65-85 | None |
| Vira (heroism) | Bilawal | Shankara | Teentaal 16 | 80-100 | +4 on climax beat |
| Bhayanaka (terror) | Marwa | Puriya | Jhaptaal 10 | 50-70 | Microtonal drift |
| Bibhatsa (disgust) | Asavari | Jaunpuri | Rupak 7 | 55-75 | None |
| Adbhuta (wonder) | Hamsadhwani | Charukeshi | Aditaal 8 | 70-90 | Modal interchange |
| Shanta (peace) | Ahir Bhairav | Shuddh Sarang | Aditaal 8 | 48-60 | None |

Signed by brother at build (RSA fixture key for tests; production key for ship).

### 2. Types (sealed records, pure-static kernels)

- `RagaId` enum (~30 ragas covering 9 rasas × primary+secondary, plus film favourites).
- `TalaId` enum (Teentaal, Rupak, Keherwa, Jhaptaal, Dhrupad Chautaal, Aditaal, Ektaal).
- `GamakId` enum (Andolan, Kampita, Sphurita, Tribhinna, Murki, Meend) — the ornamental glides that make Indian classical phrasing recognizable. **A film score without gamak is not an Indian film score.**
- `RagaGrammar` sealed record — for each `RagaId`: arohi/avarohi (ascent/descent), vadi/samvadi (king/queen notes), forbidden-note transitions, characteristic phrases (`pakad`).
- `BseScoreBundle` sealed record — `(SceneNodeId, ScoreEvent[], RagaUsed, TalaUsed, Seed, KernelTraceId, BundleHash, Signature)`.
- `ScoreEvent` sealed record — `(InstrumentId, MidiPitch, StartFrame, DurationFrames, Velocity, GamakId?, RasaWeightAtEmit, ReasonTraceTag)`.
- `BseConductor` pure-static — `Compose(scene, taste, attention, beats, seed) → BseScoreBundle`. Deterministic.

### 3. Composition algorithm (closed-form, no learned weights)

1. Pick `RagaId` from `TasteVector.RasaDominanceWeights.Argmax`; tiebreak by Seed-keyed PRNG over the (primary, secondary) pair.
2. Pick `TalaId` from rasa-raga-grammar.json based on average `BeatProposal` cadence.
3. For each `BeatProposal[i]`:
   - Anchor a `vadi`-note hit on the `sama` (cycle-1 beat).
   - Walk arohi/avarohi within the raga's grammar between beats using a seed-keyed deterministic walk biased by attention magnitude (high attention → linger on vadi; low attention → faster passage notes).
   - Insert gamak where `TasteVector.FrameRhythmBias < 0` (languid scenes).
   - Voice-lead from prior `ScoreEvent` (no forbidden raga transitions).
4. Emit `ScoreEvent[]` with reason-trace per event.

**No autoregressive model. No latent diffusion. No sample library.** Pure rule-walk + seed-keyed determinism over a hand-locked grammar.

### 4. Per-event reason trace (mandatory)

Every `ScoreEvent.ReasonTraceTag` includes:

```
VL.score.bse:scene=<NodeId> raga=<RagaId> tala=<TalaId>
  beat=<i> attn=<x,y,mag> rasa=<dominant>@<weight>
  pitch=<midi> gamak=<id> reason=<vadi-hit|passage|gamak-glide>
```

### 5. Where the music actually comes from (the audible part)

BSE emits a *score* (events). The audio is rendered by [`TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md`](./TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md) — digital waveguide models for Indian instruments. **This is the part that determines whether the audio sounds great or "horrible".** See that task for the physics.

## Definition of Done

- `BseConductor` ships pure-static; `Ns = "VL.score.bse";` echoed.
- Signed `rasa-raga-grammar.json` v0 committed.
- 30-raga grammar table with arohi/avarohi/vadi/samvadi/pakad authored + signed.
- Determinism: same `(seed, scene, taste, attention, beats)` → byte-identical `BseScoreBundle`.
- 9-scene fixture (one per rasa) renders 9 scores; each lands `vadi`-hits on cuts within ±2 frames.
- Score signed; tamper → load refusal.

## Falsifying gates

- **G-BSE1:** Replay determinism — 1000 reruns → identical score hash.
- **G-BSE2:** Beat alignment — for each `BeatProposal[i].FrameIndex`, ∃ `ScoreEvent.StartFrame` within ±2 frames AND `MidiPitch == raga.vadi`.
- **G-BSE3:** Raga grammar invariant — no `ScoreEvent` sequence violates `RagaGrammar.ForbiddenTransitions`.
- **G-BSE4:** Counterfactual rasa — flip `TasteVector` dominant rasa from Karuna to Vira → emitted score uses Bilawal/Shankara, not Bhairavi/Bageshri. Hash differs.
- **G-BSE5:** Tamper grammar.json → conductor load refuses with signed audit.
- **G-BSE6:** Cross-machine determinism — Linux x64 ≡ Windows x64 hashes.

## Dependencies

- [TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md](./TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md) — `TasteVector` input.
- [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md) — E37 DCA `AttentionVector`, E43 NES `BeatProposal[]`.
- [TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md](./TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md) — instrument bank (audio render of the score).
- [TASK_BHARAT_ACOUSTIC_LATTICE.md](./TASK_BHARAT_ACOUSTIC_LATTICE.md) — final mix into room acoustics.

## Phase

D-E. Trigger phrase: `brother proceed score engine`.

## Honesty marker

The 30-raga grammar is the bottleneck. It requires brother's review (ideally one Hindustani + one Carnatic consultant) to lock the pakad and forbidden-transitions table for each raga. **Without that table being correct, BSE will sound like a tourist's idea of Indian classical, not the real thing.** That table is the difference between "horrible" (today) and authentic. Status: **not started.** First milestone is the rasa-raga-grammar.json sign-off, not code.

## Why no public film engine does this

Hollywood scoring is hand-composed (Hans Zimmer, A.R. Rahman). AI music systems (Suno, Udio, MusicGen, MusicLM, AudioLDM, Stable Audio) are scene-blind autoregressive transformers / latent-diffusion models. **No public system couples score composition to a scene's attention-vector + rasa-vector + beat-vector under a signed seed.** That coupling is the patent surface.
