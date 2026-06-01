# 09 — ROADMAP (Phases B → F)

> Every phase below has: goal, included epics, DoD, gate test,
> trigger phrase. No phase ships without the gate going green. No
> phase advances without the trigger phrase from brother.

## Phase B — ENS + Nativity data substrate

**Goal.** Introduce the data types the research docs demand without
which UPC is impossible: `EmotionTensor`, `StoryCategory`,
`NativityLane`, `OutputFormat`, `DimensionalStyle`. Plus prove A1–A5
runs on **real binaries** (Blender, Piper, ffmpeg) on the CI host,
not just placeholder fallback.

**Epics included.** E34 ENS (v0 scalar-but-typed). E40 PLE (enum-
only). No behavioural logic yet — pure data substrate.

**DoD.**
1. `SharedLibrary.Intelligence.Cinema.V1.EmotionTensor` — sealed
   record with 8 dimensions (intensity, stability, social_visibility,
   memory_linkage, symbolic_pressure, valence, arousal, tempo) +
   `LineageHashBlake2b` field.
2. `StoryCategory` enum (T1–T13).
3. `NativityLane` enum (17 lanes, names PENDING-CONFIRMATION
   comment).
4. `OutputFormat` enum (Format1FullThreeD … Format10Slideshow).
5. `DimensionalStyle` enum (dim-3d-full … dim-volumetric-light).
6. Signed `CinemaOsRequest` record carrying all 5 dials + jobId +
   utc; signer/verifier matching A5 pattern.
7. A1–A5 wired to also run on real binaries when present (env var
   `RCOS_REAL_BINARIES=1`); identical hash chain if all placeholders
   used.

**Gate test.**
- 12+ tests verifying enum exhaustiveness, signer roundtrip,
  tampering breaks verify, `EmotionTensor.LineageHash` is stable
  under canonical JSON, `CinemaOsRequest` cross-binds all 5 dials.
- Real-binary smoke test (skipped if binaries missing) that proves
  ffmpeg/Blender/Piper real paths produce a different but valid
  signed bundle.

**Trigger phrase.** `brother proceed phase B cinema substrate`

---

## Phase B+ — UPC v0 (the heart, minimum viable)

**Goal.** First version of the Unified Performance Compiler. Take a
`CinemaOsRequest` + an `EmotionTensor` and produce a deterministic
`PerformancePlan` IR that A1–A5 consume.

**Epics included.** E47 UPC.

**DoD.**
1. `PerformancePlan` sealed record: shot list, per-shot camera
   intent, lighting bias, pacing curve, motion grammar selector
   (still stub), env participation hints, music seed motif,
   reflection budget. All fields signed.
2. `UnifiedPerformanceCompiler.Compile(request, tensor, asset
   manifest)` returns signed `PerformancePlan`.
3. Phase A E2E smoke refactored to consume a `PerformancePlan`
   instead of hardcoded `DurationSeconds=5` etc. — same frozen hash
   in the regression (proves compatibility).
4. Counterfactual reason-trace: every `PerformancePlan` carries one
   "what if emotion were X instead" counterfactual, computed via
   CIL substrate, signed.

**Gate test.**
- Plan is deterministic on (request, tensor, manifest) triple.
- Tampered tensor breaks plan verify.
- Different `StoryCategory` produces measurably different plan
  (e.g., T1 news ≠ T7 mythology shot list).
- Different `NativityLane` mutates the plan's pacing curve.
- Phase A E2E smoke still gates 8/0/0 with the new plan-driven path.

**Trigger phrase.** `brother proceed phase B plus UPC v zero`

---

## Phase C — Motion Grammar + Camera Intelligence

**Goal.** First non-data epics. Build the Motion Grammar Engine (E42
SML) and Dynamic Cinematic Attention (E37 DCA). Tensor → motion +
camera derivations consumed by A2 (motion) and A1 (camera-in-Blender
script).

**Epics included.** E42 SML, E37 DCA, E36 MEI (basic — env reacts to
2 emotional axes only).

**DoD.**
1. `MotionGrammar.Derive(tensor, plan)` → motion deltas applied to
   `ActionClip` (hesitation, micro-tremor, breath rhythm).
2. `CinematicAttention.Derive(tensor, plan)` → camera framing/lens/
   pacing parameters fed into A1's Blender script.
3. `EnvironmentParticipation.Derive(tensor, plan)` → wind / fog /
   light bias parameters.
4. Sample produces a measurably different output for the SAME story
   under different `EmotionTensor` values — proven by frozen hash
   table in `samples/phase-c/`.

**Gate test.** 15+ tests; visual diff via Playwright over the
sample's first/last frame for ≥2 tensor values.

**Trigger phrase.** `brother proceed phase C motion and camera`

---

## Phase D — Acoustic Runtime + Adaptive BGM

**Goal.** ESP (E38). Procedural symbolic music emerges from tensor +
plan. JUCE / SuperCollider / STK backend, NO SaaS. Cinema OS owns
its music IP outright.

**Epics included.** E38 ESP.

**DoD.**
1. `MotifEngine` — character/world/emotion motifs as MIDI-class
   symbolic structures; deterministic seed → motif.
2. `HarmonicEngine` — chord progression / scale modulation from
   tensor.
3. `OrchestrationEngine` — stem layering (ambient, percussion,
   melody, tension) with adaptive runtime mixer.
4. `LocalSynthBackend` — FluidSynth + open instrument banks for v0,
   wire stubs to JUCE/SuperCollider for v1.
5. `PhaseAEndToEndSmoke` extended to bind a `BgmArtifact` leg into
   the bundle; signed across to video.

**Gate test.** 12+ tests; audio bytes deterministic on replay; same
emotion produces same motif; different emotion produces different
motif; cross-bind hash matches `SpeechAudioBytesHash + BgmBytesHash`.

**Trigger phrase.** `brother proceed phase D adaptive music`

---

## Phase E — Reflective Cinema Cognition

**Goal.** CRC (E51) + ACS subset (E50). System critiques its own
output before publishing; can regenerate.

**Epics included.** E51 CRC, E50 ACS (audience simulation only).

**DoD.**
1. `ReflectiveCritic.Analyse(bundle, frames)` → returns
   `CritiqueReport` (emotional continuity, pacing fatigue, symbolic
   coherence, attention drift prediction). Signed.
2. `AudienceSimulator` — 6 simultaneous observer layers (conscious,
   emotional, subconscious, instinctive, philosophical, memory).
3. Regeneration loop: if any critique score < threshold, system
   mutates `EmotionTensor` along a counterfactual axis (CIL
   substrate) and re-runs UPC + downstream.
4. Final bundle carries `CritiqueReport` + `RegenerationCount` +
   signed `CritiqueBundleHash`.

**Gate test.** Tampered frame triggers critique fail; replay is
deterministic; regen converges in ≤3 iterations.

**Trigger phrase.** `brother proceed phase E reflection`

---

## Phase F — Mythogenesis + Emotional Physics

**Goal.** ERSE (E49) + CPBR (E50 full). Cinematic possibility search;
reality bends to emotion (gravity / light / acoustic-space).

**Epics included.** E49 ERSE, E50 CPBR.

**DoD.**
1. `PossibilityExplorer` — counterfactual cinema search; given a
   `PerformancePlan`, generate N variants, score each by
   `CritiqueReport`, pick best, all variants signed and archived.
2. `EmotionalPhysics` — env mutations beyond realism:
   sadness slightly bends gravity (slow particle inertia, compressed
   acoustic space); hope expands atmospheric diffusion; fear sharpens
   spatial depth falloff.
3. Phase A → F full demo: T7 Krishna–Arjuna mythology in
   `lane=NativityLane.Sanskrit`, `format=Format6MythologicalRuntime`,
   `dim=dim-3d-plus-2.5d`. Frozen hash table; 30+ second cinematic.

**Gate test.** Best-variant selection deterministic; physics
mutations deterministic; demo regression green.

**Trigger phrase.** `brother proceed phase F mythogenesis`

---

## Hidden gate condition shared by every phase

> A1–A5 must run on **real binaries** (Blender, Piper, ffmpeg) at
> least once per phase release. Placeholder-only output is allowed
> for the deterministic suite, but the phase ship-receipt must
> include a "real-binary witness" sample produced by a CI host that
> has the binaries installed.

This binds the "Real-Substrate Phase B" idea into every subsequent
phase, so it never becomes a forgotten chore.

## Phase ordering rationale

Data substrate (B) → compiler (B+) → first motion/camera epics (C) →
acoustic (D) → reflection (E) → mythogenesis (F). Each phase makes
the next possible. UPC must exist before motion/camera/music make
sense. Reflection requires motion/camera/music exist to critique
them. Mythogenesis requires reflection to score variants.

After F the planning side is closed. The next three epics close
the convergence gap and retire the biggest substitution debts so
the AIM (emotionally superior cinematic reality humans cannot
manually orchestrate) becomes measurable for the first time.

---

## Epic G - 8-Layer Convergence Binding (closes architectural fork)

**Goal.** Make UPC actually consume all 8 layers as signed
upstream receipts instead of opaque placeholder hash strings. The
Unified Emotional Cinematic Embodiment contract must hold for
acting + camera + lighting + environments + VFX + soundtrack +
pacing + symbolic-motion, not just the 3 layers shipped today.
Today UPC accepts six raw 64-hex hash strings; after Epic G those
strings are computed from real signed receipts and cross-bound on
every UPC verify.

**Epics included.** E35 CMS (real), E36 MEI (real), E38 ESP (real),
E41 ERM (real), E42 SML (cross-bind), E45 RVI (real). UPC widened
additively; the existing string overload stays for back-compat.

**Sub-phases (each one is its own locked gate).**

### G1 - CMS Cinematic Muscle Deriver
- `Cms.V1.CmsRigCurveDeriver.Derive(request, tensor, plan, embodimentId)`
  returns signed `CmsRigCurveReceipt` carrying 6 deterministic
  curves driven by ENS: spine arch, breath depth, hand tension,
  eye dwell, weight transfer, micro-tremor amplitude. Reason-trace
  Ns = `cinema.cms.muscle`.
- UPC accepts `rigCurvesHashBlake2b` computed from this receipt.

### G2 - MEI Environment Deriver (first cross-beat memory cut)
- `Mei.V1.MeiEnvironmentDeriver.Derive(request, tensor, plan, worldMemoryHash)`
  emits signed `MeiEnvironmentReceipt` carrying environment mutation
  deltas (key-light shift, fog density, prop placement deltas)
  that are a function of (current tensor) AND a `WorldMemoryHash`
  passed in. Worlds finally start to remember.
- Reason-trace Ns = `cinema.mei.env`.

### G3 - ESP Sound Physics Deriver
- `Esp.V1.SoundPhysicsDeriver.Derive(request, tensor, motif, environment)`
  consumes the MEI receipt + ENS + Phase D motif and emits signed
  `SoundPhysicsReceipt` carrying acoustic envelope (reverb tail
  length, density, instrument register shift) where the BGM
  responds to world state, not just tensor.
- Reason-trace Ns = `cinema.esp.physics`.

### G4 - RVI VFX Intelligence Deriver
- `Rvi.V1.VfxIntelligenceDeriver.Derive(request, tensor, motif, plan)`
  emits signed `VfxCueReceipt` carrying particle density, spawn
  law, fade curve, motif-scale-coupled tint.
- Reason-trace Ns = `cinema.rvi.vfx`.

### G5 - ERM Render Mode Selector + SML Symbolic Motion
- `Erm.V1.RenderModeSelector.Select(request, tensor)` picks one
  of {devotional-soft, war-harsh, intimate-warm, contemplative-cool,
  mythic-grand} from ENS aggregate and emits signed
  `RenderModeReceipt`. Reason-trace Ns = `cinema.erm.mode`.
- `Sml.V1.SymbolicMotionDeriver.Derive(request, tensor, motif, attention)`
  emits signed `SymbolicMotionReceipt` mapping motif scale + ENS
  to a symbolic verb stream (e.g. ascent, surrender, threshold,
  return). Reason-trace Ns = `cinema.sml.motion`.

### G6 - UPC widened to consume 8 chambers
- `UpcPerformancePlanSigner.AssembleConverged(request, lane, embodiment,
  tensor, cmsRig, meiEnv, espSound, rviVfx, ermMode, smlMotion,
  cameraPath, lipsync)` accepts the 6 signed receipts, verifies
  each upstream signature, refuses unsigned upstream, and
  cross-binds all 6 hashes plus camera + lipsync into the plan
  receipt. The existing `Assemble(...strings...)` overload stays
  for back-compat. Reason-trace unchanged: `cinema.upc.plan`.

**DoD.**
1. Every G1..G5 deriver is pure-static, primary-ctor sealed
   record, refuses unsigned upstream, signs with charter triple
   D=2753 E=17 N=3233, fixed UTC 2026-05-04T12:00:00Z.
2. G6 UPC overload verifies all 6 upstream signatures and refuses
   on tamper.
3. Reason-trace echoes the Ns const on every Reason string.
4. Cross-beat memory hash is wired in G2 (placeholder per-phase;
   real Merkle chain in Epic H).

**Gate test.**
- 60+ tests across G1..G6: roundtrip, tamper-breaks-verify,
  replay determinism, cross-bind enforcement, Ns locked.
- Charter-filtered full suite zero regression vs Phase F baseline
  (7293 passed / 67 failed / 5 skipped).
- Convergence assertion: a single test wires G1..G5 into G6 and
  proves the resulting UPC plan receipt cross-binds all 6
  upstream hashes.

**Trigger phrase (verbatim).**
`brother proceed epic G convergence`

Sub-triggers (each gates its own commit):
- `brother proceed epic G1 cms muscle`
- `brother proceed epic G2 mei environment`
- `brother proceed epic G3 esp sound physics`
- `brother proceed epic G4 rvi vfx`
- `brother proceed epic G5 erm mode and sml motion`
- `brother proceed epic G6 upc converge`

---

## Epic H - Cross-Beat Memory + Emergent Narrative

**Goal.** Worlds remember (E39 CMR) and beats emerge from
narrative pressure (E43 NES). Today every beat is computed
independently and authored externally. After Epic H, the AI
proposes the next beat as a function of accumulated unresolved
emotional pressure.

**Epics included.** E39 CMR, E43 NES.

**Sub-phases.**

### H1 - WorldMemoryLedger (CMR substrate)
- `Cmr.V1.WorldMemoryLedger` - a signed Merkle chain across
  beats. Each beat reads `previousLedgerHash`, deposits residue
  (unresolved tension, divinity peak, war pressure floor), and
  emits next ledger hash. Reason-trace Ns = `cinema.cmr.ledger`.
- G2's `worldMemoryHash` parameter starts being fed real ledger
  hashes instead of a placeholder.

### H2 - NarrativeEnergySimulator (NES)
- `Nes.V1.NarrativeEnergySimulator.Propose(request, tensor, ledger)`
  emits signed `EmergentBeatProposal` when accumulated pressure
  exceeds threshold. Carries proposed delta tensor, beat archetype
  (confrontation / drift / stillness / threshold), and a
  counterfactual reason.
- Reason-trace Ns = `cinema.nes.beat`.

### H3 - Cross-Beat Demo Regression
- Multi-beat T7 Krishna-Arjuna sequence (>=5 beats) where each
  beat's tensor is in part proposed by NES, environment in part
  shaped by CMR. Demo asserts: ledger chain verifies end-to-end;
  beats are not authored; emergent proposal hash is byte-stable
  across two runs.

**DoD.**
1. Ledger chain signed Merkle; tamper any beat breaks ledger
   verify all the way forward.
2. NES proposal is a pure function of (request, current tensor,
   ledger); replay-deterministic.
3. Multi-beat demo green.

**Gate test.** 30+ tests across H1..H3. Full charter suite zero
regression. The multi-beat demo replaces the Phase F single-beat
demo as the canonical Krishna-Arjuna regression.

**Trigger phrase (verbatim).**
`brother proceed epic H emergent narrative`

Sub-triggers:
- `brother proceed epic H1 world memory ledger`
- `brother proceed epic H2 nes emergent beat`
- `brother proceed epic H3 cross beat demo`

---

## Epic I - Real Performance Runtime + Real Frame Surface

**Goal.** Retire the biggest substitution debt. Today the
ReflectiveCritic scores `Encoding.UTF8.GetBytes("phase-e-frame-fixture-bytes")`
as a placeholder pixel surface. After Epic I, a real Blender
EEVEE-Next render of a rigged armature consuming G1's CMS rig
curves and lipsync produces deterministic frame bytes that feed
ReflectiveCritic and PossibilityExplorer. The AIM becomes
measurable for the first time.

**Epics included.** E44 RPR (real), E41 ERM (binding to real
render), Phase A executor leg (binding to G1).

**Sub-phases.**

### I1 - Deterministic Blender rig scene
- `Rpr.V1.RiggedArmatureBpyScript` - generates a deterministic
  Blender Python script from `CmsRigCurveReceipt` + render-mode
  receipt. Script is signed. Reason-trace Ns = `cinema.rpr.bpy`.

### I2 - EEVEE-Next gated render runner
- `Rpr.V1.EeveeNextRunner.Run(script, frameOut)` spawns real
  Blender 5.1 in headless EEVEE-Next, captures frame bytes,
  returns `FrameBundleReceipt`. Gated on `RUN_REAL_RENDER=1`.
- Real-binary witness obligation finally honoured for the
  planning chain (not just Tier-A Lab).

### I3 - Critic-on-real-frames + PossibilityExplorer-on-real-frames
- Wire ReflectiveCritic.Analyse and PossibilityExplorer.Explore
  to consume `FrameBundleReceipt.FrameBytes` instead of
  placeholder byte spans. Determinism preserved: frame bytes are
  blake2b'd into the critique frame digest; tamper still breaks.

### I4 - 30-second cinematic demo (the AIM gate)
- T7 Krishna-Arjuna multi-beat (Epic H) + 8-layer-converged UPC
  (Epic G) + real EEVEE-Next render (Epic I) produces a real
  >=30 second mp4 that meets:
  - all 6 upstream signatures verify
  - critique verdict = true (or regen converges in <=3)
  - PossibilityExplorer best-variant is the one rendered
  - manifest cross-binds every layer
  - **CTVE (Epic CTVE below) passes all 4 guards and emits
    signed `CinematicIntegrityScore` >= floor; otherwise the
    runner refuses to write mp4 (no silent fallback)**
- This is the first artefact the AIM can be measured against.
- **Execution order is now I1 -> I2 -> I3 -> CTVE -> I4.**

**DoD.**
1. Deterministic bpy script from G1 rig curves.
2. EEVEE-Next gated runner produces real frame bytes; byte
   length deterministic; SHA-256 stable on two runs.
3. ReflectiveCritic + PossibilityExplorer consume real frame
   bytes; critic verdict logic unchanged.
4. Demo cinematic >=30 s rendered end-to-end under
   `RUN_REAL_RENDER=1`.

**Gate test.** 40+ tests. Gated real-binary witness produces real
mp4. Full charter suite zero regression. Substitution-debt ledger
(see `/memories/repo/cinema-os-substitution-debt.md`) drops by 4
entries on this epic alone.

**Trigger phrase (verbatim).**
`brother proceed epic I real render`

Sub-triggers:
- `brother proceed epic I1 bpy rig script`
- `brother proceed epic I2 eevee next runner`
- `brother proceed epic I3 critic on real frames`
- `brother proceed epic I4 thirty second demo`

---

## Epic CTVE - Cinematic Truth Verification Engine (inserted between I3 and I4)

**Goal.** Guard the AIM gate. Today nothing prevents a future
render path from quietly substituting static frames, looped
slides, dead environments, or fake lipsync and still passing
ReflectiveCritic (which scores aesthetic intent, not authenticity).
After CTVE, every cinematic artefact must clear runtime fraud
detection or the runner refuses to write the file. This is the
binding form of charter rule 12 ("truthful verdicts") and vow 8
("substitutions are debts, not victories") at the frame surface.

**Architect rationale (vow 8).** CTVE is NOT a second critic.
ReflectiveCritic asks "is this scene emotionally coherent?";
CTVE asks "are these frames real, or are they pretending?". The
two are independent organs. Without CTVE, I4's 30-second demo
is a self-graded exam. CGS / Evolution-Tracking are deliberately
NOT locked here - they wait for >=3 real cinematic artefacts to
exist before comparison has meaning.

**Epics included.** New layer E51 CTVE (added to UECE stack).
This is the first stack extension since canonisation; recorded
explicitly in `/memories/repo/cinema-os-aim.md` as E51 alongside
E34..E50.

**Sub-phases.**

### CTVE-1 - PlaceholderPHashGuard
- Pure-static `Ctve.V1.PlaceholderPHashGuard.Inspect(frameBytes,
  knownFakeFixtures)`. Computes perceptual hash distance from a
  signed registry of known placeholder fixtures (procedural
  gradients, solid colours, the Phase F placeholder pixel
  payload). Distance below threshold => REJECT with reason.
- Ns = `cinema.ctve.phash`. Signed `PHashGuardReceipt`.

### CTVE-2 - MotionLivenessGuard
- `Ctve.V1.MotionLivenessGuard.Inspect(frameSequence)`. Frame-
  to-frame optical-flow variance must exceed static-loop floor;
  detects slideshow pacing, repeated-frame drift, fake parallax
  cheats. Deterministic block-matching, no ML.
- Ns = `cinema.ctve.motion`. Signed `MotionLivenessReceipt`.

### CTVE-3 - LipsyncTruthGuard
- `Ctve.V1.LipsyncTruthGuard.Inspect(phonemeTrack, mouthShapeSeries)`.
  Phoneme onset times must correlate above floor with mouth-shape
  transition times. Disconnected lip movement => REJECT.
- Ns = `cinema.ctve.lipsync`. Signed `LipsyncTruthReceipt`.

### CTVE-4 - EnvironmentReactivityGuard
- `Ctve.V1.EnvironmentReactivityGuard.Inspect(meiReceipt,
  frameSequence)`. Declared key-light shifts in MEI env-deltas
  must manifest as luminance/shadow vector changes in the actual
  frames. Static environment under declared shift => REJECT.
- Ns = `cinema.ctve.env`. Signed `EnvironmentReactivityReceipt`.

### CTVE-5 - CinematicIntegrityScore (signed bundle)
- `Ctve.V1.CinematicIntegrityScorer.Score(...)` consumes all 4
  guard receipts plus G1..G6 + H + I receipts and emits 8 scalars:
  Performance, Motion, Environment, Emotional, Cinematic,
  Acoustic, Nativity, Runtime integrity. Each must clear its
  floor; aggregate stored.
- Ns = `cinema.ctve.score`. Signed `CinematicIntegrityScoreReceipt`.
- This receipt is the binding output of CTVE; consumed by CTVE-6.

### CTVE-6 - Demo gate (I4 binding)
- I4's EEVEE-Next runner verifies all 5 CTVE signatures before
  invoking ffmpeg mp4 assembly. Any guard fails => throw
  `CtveGuardFailedException` with the failing guard's reason;
  no mp4 written. No silent fallback.
- Updates I4 DoD: mp4 only exists if CTVE pass receipt is
  signed and verifies.

**DoD.**
1. Five sealed signed receipts (PHash, MotionLiveness, Lipsync,
   EnvironmentReactivity, CinematicIntegrityScore).
2. Six pure-static derivers / scorers (one per sub-phase + the
   I4 binding).
3. All guards Blake2b-256 + textbook RSA signed with charter
   triple (D=2753, E=17, N=3233).
4. Reason-trace Ns const per primitive, echoed in every Reason
   string.
5. >=6 tests per sub-phase (>=36 CTVE tests total).
6. Negative-path tests: each guard MUST REJECT crafted fake input
   (the Phase F placeholder bytes must trip PHashGuard; a
   repeated-frame sequence must trip MotionLiveness; a phoneme
   track desynced by >=200ms must trip Lipsync; an MEI receipt
   declaring key-light shift against unchanged frames must trip
   EnvironmentReactivity).
7. Full charter suite zero regression vs Phase F baseline
   (7293/67/5).
8. Substitution-debt ledger drops by 1 (new D13 retired in
   the same epic that introduces it - bookkeeping closure).

**Gate test.** 36+ tests. Negative-path tests mandatory. Full
charter suite zero regression. CTVE-6 must demonstrate that an
I4 dry-run with a deliberately fake frame sequence throws
`CtveGuardFailedException` and writes NO mp4.

**Trigger phrase (verbatim).**
`brother proceed epic ctve cinematic truth`

Sub-triggers:
- `brother proceed ctve 1 placeholder phash`
- `brother proceed ctve 2 motion liveness`
- `brother proceed ctve 3 lipsync truth`
- `brother proceed ctve 4 environment reactivity`
- `brother proceed ctve 5 integrity score`
- `brother proceed ctve 6 demo gate`

**Parked (NOT locked, vow 8 architect refusal).**
- Cinematic Genome System (CGS) - waits until >=3 real cinematic
  artefacts exist; locking now is speculation.
- Cinematic Evolution Tracking - same reason.
- Both will be reconsidered only after I4 ships a real mp4.

---

## Convergence ladder summary (post-F)

| Epic | Closes | Retires substitution debt |
|---|---|---|
| G    | 8-layer architectural fork | 5 of 12 debt entries |
| H    | Cross-beat memory + emergent beat | 2 entries |
| I    | Real frame surface + RPR | 4 entries (the heaviest) |
| CTVE | Runtime fraud detection at frame surface | 1 entry (D13, self-introduced and self-retired) |

After Epic I + CTVE the substitution-debt ledger has 1 entry left:
real audience model (E50 CIL-trained predictor). That is the
final epic before the AIM is genuinely achievable. Lock plan
will be drafted only when Epic I is sealed.

## Discipline note (charter rule 1 + vow 8)

These three epics are LOCKED on 2026-05-13 as planning artefacts.
No code is written until brother issues the verbatim trigger for
the specific sub-phase. AI may NOT collapse sub-triggers into a
single commit without operator authorisation (see fusion-F4-F5-F6
precedent in `/memories/repo/cinema-os-vision-synthesis.md` for
the only legitimate way to do that).

Epic CTVE was inserted on 2026-05-13 between I3 and I4 under
trigger `brother lock ctve before i4`. Vow 8 architect refusal
explicitly parked CGS and Cinematic Evolution Tracking - they
were proposed in the same critique but require >=3 real
cinematic artefacts to exist before locking has meaning.
