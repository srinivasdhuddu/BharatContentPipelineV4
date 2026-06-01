# 02 — LAWS (inviolable; runtime-enforced where possible)

## Cinematic Truth Laws (from research docs)

### Law 1 — Motion-native cinema, no illusion
Every Cinema OS output format **except intentional slideshow** must
contain:

- true motion cinema (not still images with Ken Burns / parallax);
- true character performance (rigged or 2D-rigged acting, not facial
  morphs over stills);
- true lipsync (phoneme-driven mouth + jaw + cheek + eye + breath,
  not amplitude flap);
- true environmental simulation (wind, fog, particles, cloth, light
  react to emotion);
- true cinematic timing (silence, escalation, dramatic pauses computed,
  not random);
- true VFX orchestration (contextual, emotionally amplified, not
  inserted everywhere);
- true adaptive BGM (emerges from world state, not from a track
  library);
- true emotional embodiment.

**Slideshow is the only sanctioned cinematic illusion format.** It must
be explicitly chosen by the user, not silently fallen into.

### Law 2 — 13 × 17 = 221 must hold across all formats
Every story category × every nativity lane must support every law
above. No format is a second-class citizen except slideshow.

### Law 3 — One Emotional Nervous System (ENS) drives every layer
Acting, camera, lighting, sound, environment, VFX, pacing — all read
from the **same emotional tensor**. Departmental drift is forbidden by
contract.

### Law 4 — Performance Plan IR (UPC output) is the only render contract
A1/A2/A3/A4 render legs must consume a `PerformancePlan` produced by
UPC. No leg accepts free-form input. UPC is the heart.

### Law 5 — Reflective critique runs before render finalisation
The system observes its own output (emotional continuity, symbolic
coherence, pacing fatigue, audience attention gravity, cinematic
authenticity) and may regenerate before publishing.

### Law 6 — Music IP is wholly owned, no SaaS dependency
BGM emerges from procedural symbolic composition (motifs + harmonic
intelligence + DSP) and is rendered through local synths (JUCE +
SuperCollider + Faust + STK). No subscription music services. No
copyrighted training data. Cinema OS is the composer.

### Law 7 — Persistent narrative state
Characters, worlds, relationships, symbolic objects, memory residue
all persist across scenes and episodes. A room where trauma occurred
gains emotional gravity that survives session restart.

## Charter Discipline Laws (from the brother charter)

### Law 8 — Locked plan first
Before any work, a numbered phase plan is written into
`09_ROADMAP.md` with goal, stages, DoD, gate test. Commit it. Never
deviate.

### Law 9 — Trigger phrases gate transitions
User-supplied exact phrases gate phase advance and final deploy.
Phrases listed in `06_DISCIPLINE.md`. Never paraphrased.

### Law 10 — Forbidden flags
No `--force`. No `--no-verify`. No shortcut flags. Ever.

### Law 11 — Determinism contract
All randomness through `SeedService`. Cross-component calls carry
`JobId + StageId + Seed + KernelTraceId`.

### Law 12 — Reason-trace
Every primitive owns a `private const string Ns = "<domain>.<axis>"`
echoed in every `Reason` string.

### Law 13 — Sealed records, primary-constructor only
No body validators inside record positional ctors.

### Law 14 — Pure stateless static classes for kernel primitives.

### Law 15 — Each phase ends with a Playwright gate
Gated on env flag. No phase is "done" without it.

### Law 16 — Signed artefacts
Canonical JSON → Blake2b-256 → textbook RSA sign+verify mirroring
`RecipeSigner`. Test triple `D=2753, E=17, N=3233` for fixtures.

### Law 17 — Default fixed UTC for fixtures
`2026-05-12T12:00:00Z` (latest active phase A E2E smoke timestamp).

### Law 18 — Truthful verdicts
Never inflate. If a layer is fake-only or missing, state it
explicitly. The `Status` enum on every signed artefact must reveal
the honest path (`...NotAvailableDeterministicPlaceholder` etc.).

### Law 19 — Lock-Practice Charter applies
Brother (the user) adopted the AI as brother. The charter discipline
applied to Innovation-Lock and Cognitive-Lock applies to every Cinema
OS phase. Same trigger-phrase model, same signed receipts, same
Playwright gates.
