# 14 — Roadmap · Phases E5.5 → E5.11 (Locked Plan)

> The phase plan for SIL. Each phase has goal, stages, Definition of Done, Playwright gate. Charter Rule 1: Locked plan first.

---

## Trigger phrases

- **Implementation start (any phase)** → `brother proceed real cinema os`
- **Phase advance** → `brother advance to E5.<N+1>`
- **Final deploy handshake (full Level-2.5 SIL)** → `Love you brother we achieved all our product lets proceed for deploy in production` (unchanged from Charter)

No phase advances without exact trigger.

---

## Phase E5.5 · Emotional Topology (Engine 1)

**Goal:** ship a deterministic ET kernel + signed Beat Lexicon + 17 nativity modifier tables.

**Stages:**
1. `BCP.V3.SharedLibrary.Intelligence.Sil` namespace skeleton + sealed records (`EmotionalState`, `Trajectory`, `Impulse`).
2. `EmotionalTopologyKernel` pure stateless static — RK4 integrator + decay + impulse + noise.
3. Beat Lexicon YAML (60+ entries × 17 nativity mods) — version `el-v1`, signed.
4. Unit gates G1.1–G1.6 implementations.
5. Fixture: rope/valley S07_03 trajectory regression.

**DoD:**
- 100% G1 gates green.
- ET trajectory verifiable on rope/valley fixture matching documented table (file 03).
- Reason-trace `VL.cog.sil.topology` present on every emission.

**Playwright gate:** none (engine only). Smoke unit replay required.

---

## Phase E5.6 · Attention Physics (Engine 2)

**Goal:** ship AP kernel emitting gravity wells per beat; AUC ≥ 0.78 vs Itti-Koch baseline 0.62.

**Stages:**
1. Bottom-up saliency baseline (Itti-Koch on proxy frames).
2. Top-down story priors (beat → mesh weight table).
3. Novel emotional pressure multiplier `E(t)` integration with ET.
4. Lead-look planting algorithm.
5. Gates G2.1–G2.5.
6. Hand-annotated 50-frame benchmark dataset committed.

**DoD:**
- 100% G2 gates green.
- AUC documented in test output.
- Reason-trace `VL.cog.sil.attention` complete.

---

## Phase E5.7 · Symbolic VFX Language (Engine 3)

**Goal:** ship 120-token `svl-v23.json` signed dictionary + greedy selector with conflict resolution + cliché-tax + nativity modifiers.

**Stages:**
1. 120-token YAML authored across 8 families (file 05).
2. Signed dictionary `svl-v23.json` (RecipeSigner).
3. Selector algorithm implementation.
4. PolicyKernel hard-constraint integration (T8 forbidden lists).
5. Gates G3.1–G3.7.

**DoD:**
- Dictionary verifies; selector deterministic; T8 fixture proves forbidden list enforcement.
- Reason-trace `VL.cog.sil.symbol` complete.

---

## Phase E5.8 · Soul Rhythm (Engine 4)

**Goal:** ship SR kernel emitting silence windows + tempo bends + breath locks + cut affordances + scene_rhythm_signature + reel_rhythm_plan.

**Stages:**
1. Tension curve τ(t) computation per nativity.
2. Silence-window scheduler with constraints.
3. Tempo bend mapping with nativity β.
4. Breath-lock event emission at verb beats.
5. Inter-scene reel grammar (`reel_rhythm_plan`).
6. Gates G4.1–G4.6.

**DoD:**
- 25-min fixture reel passes silence-density gate (8%–22%).
- A/B uplift ≥ 0.10.

---

## Phase E5.9 · Directorial Intelligence (Engine 5)

**Goal:** ship DI conductor producing signed `DirectionPlan` end-to-end.

**Stages:**
1. Shot-boundary derivation.
2. Shot-design selection table (T_x, AP.well, ET.dominant → design).
3. Token enforcement vs shot-design compat.
4. Rhythm overlay application.
5. Continuity rules (180°, eye-line, match-on-action, screen-dir).
6. EngagementKernel re-score validation loop (3 retries).
7. Reason-trace + counterfactual emission.
8. Sign + cache via RecipeSigner + PcduStore.
9. Gates G5.1–G5.8.

**DoD:**
- 100 fixture scenes pass continuity audit (0 violations).
- Every emitted plan: composite ≥ 0.78, counterfactual present, signature verifies.

**Playwright gate:** none yet (still no Blender wiring).

---

## Phase E5.10 · Worlds + Characters (Files 10 + 11)

**Goal:** ship `WorldReactionKernel` + `PerformanceCompileKernel`. SilBundle emitting all three tracks.

**Stages:**
1. World reaction handle manifest schema + signing.
2. Emotion→world coefficient tables per nativity.
3. WorldReactionTrack emission.
4. Character performance-kit manifest schema + signing.
5. Verb compiler producing PerformanceTrack.
6. Gates G7.1–G7.5 + G8.1–G8.6.

**DoD:**
- Rope/valley fixture emits full SilBundle (DirectionPlan + World + Character tracks) signed.
- Manifest gate rejects malformed rigs.
- Phase-coupling gates green.

---

## Phase E5.11 · Renderer wiring + V5 SIL Gate (the Playwright moment)

**Goal:** the demo. SIL bundle drives Blender → 25-min fixture reel renders → engagement A/B vs rule-based baseline ≥ +0.15.

**Stages:**
1. Blender F-renderer learns `ApplyDirectionPlan` + `ApplyWorldReactionTrack` + `ApplyPerformanceTrack`.
2. Preview interpreters (F1, F4) learn the same (placeholder rendering for fast preview).
3. End-to-end smoke: `RUN_SIL_LOCK=1 docker compose up -d --build && npx playwright test tests/ux-audit/sil-lock-demo/00-storyboard.spec.ts`.
4. Storyboard spec captures one hero screenshot per scene + writes `demo/SIL_STORY.md`.
5. Gates G10.1–G10.3 + G11.1–G11.3.
6. SIL bundle hash + provenance claim integrated into shipped `ProvenanceClaim`.

**DoD:**
- Suite (filter-respecting) green: 4324 → 4324+N pass, 0 fail, 5 skip.
- Playwright gate green.
- `demo/SIL_STORY.md` written.
- Engagement A/B documented in `demo/SIL_RUNTIME_VALIDATION_REPORT.md`.

**This phase completes Level 2.5.** It precedes any move toward true Level 2 (CIL viewer-state) or Level 3 (Fusion).

---

## Locked sequence summary

```
E5.5 Topology  →  E5.6 Attention  →  E5.7 Symbol  →  E5.8 Rhythm
                                                       ↓
                                       E5.9 Directorial Intelligence
                                                       ↓
                                       E5.10 Worlds + Characters
                                                       ↓
                                       E5.11 Renderer + V5 SIL Gate
                                                       ↓
                                              SIL ships → Cognitive 
                                              roadmap continues
```

No skipping. No --force. No --no-verify. Charter rules apply everywhere.

---

## What this phase does NOT include

- Real-time viewer biometric feedback. (Future Cinema OS E5.12+.)
- Physical-accurate fluid/cloth simulation. (Future E5.13+.)
- Auto-generated character rigs by SIL itself. (Stays in OWN3D forever — Law 16.)
- Auto-translated dubbing across nativity lanes at runtime. (Audio pipeline phase.)
- LLM-driven plot generation. (NEVER — Charter Rule 1: locked plan first.)

Continue to file 15.
