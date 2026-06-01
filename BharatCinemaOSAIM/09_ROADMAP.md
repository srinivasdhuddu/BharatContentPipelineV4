# 09 — Roadmap

← Back to [AIM.md](./AIM.md)

Three locked roadmaps run in parallel paths under distinct trigger phrases. Each phase has a goal, a Definition of Done, and a gate.

---

## Roadmap A — Cinematic Engine Build-Out (Phases B → F)

**Master trigger:** `love you brother` (self-driving advance through B → B+ → C → D → E → F).
**Sub-triggers:** specified per phase below.

### Phase B — ENS + Nativity data substrate

- **Trigger:** `brother proceed phase B cinema substrate`
- **Goal:** Introduce all five enums (StoryCategory, NativityLane, OutputFormat, DimensionalStyle, EmotionTensor) + prove A1–A5 run on real binaries with `RCOS_REAL_BINARIES=1`.
- **Epics:** E34 ENS (v0), E40 PLE (enum-only).
- **DoD:**
  - `EmotionTensor` record (8 axes, range [-1, 1] or [0, 1] per axis), deterministic `Sample(beatId, seed)`.
  - All five enums typed.
  - `CinemaOsRequest` signed record (canonical JSON → Blake2b → RSA).
  - A1–A5 wired to real binaries with honest fallback.
  - `EmotionTensor.LineageHash` stable under canonical JSON.
- **Gate:** 12+ tests covering enum exhaustiveness, signer roundtrip, tampering breaks verify, real-binary smoke.

### Phase B+ — UPC v0 (the heart)

- **Trigger:** `brother proceed phase B plus UPC v zero`
- **Goal:** First Unified Performance Compiler. `(CinemaOsRequest, EnsEmotionalTensor) → PerformancePlan IR`.
- **Epic:** E47 UPC.
- **DoD:**
  - `PerformancePlan` IR record (signed, canonical-JSON).
  - `UnifiedPerformanceCompiler.Compile(request, tensor, manifest)`.
  - Phase A E2E refactored to consume `PerformancePlan` (no free-form input to legs — Law 4).
  - Counterfactual reason-trace field populated.
- **Gate:** Determinism (same inputs → byte-identical plan), tampering breaks verify, different StoryCategory/NativityLane produces measurably different plan, Phase A smoke still gates 8/0/0.

### Phase C — Motion Grammar + Camera Intelligence + Procedural Assets

- **Trigger:** `brother proceed phase C motion and camera`
- **Goal:** First non-data epics. Motion deltas + camera derivations + procedural asset cache.
- **Epics:** E42 SML, E37 DCA, E36 MEI (basic), Procedural Asset Engine deepening (already partially landed in Pae/V1).
- **DoD:**
  - `MotionGrammar.Derive(...)` — hesitation, micro-tremor, breath.
  - `CinematicAttention.Derive(...)` — emotion-driven framing / lens / dolly.
  - `EnvironmentParticipation.Derive(...)` — basic wind / fog / light response.
  - Asset V2 spine: identity hash, voice DNA, costume layering.
- **Gate:** 15+ tests. Playwright visual diff on 2+ tensor values producing visibly different outputs. Cross-machine byte-identical procedural humanoid.

### Phase D — Acoustic Runtime + Adaptive BGM

- **Trigger:** (not yet specified)
- **Goal:** Owned-IP procedural music. No SaaS.
- **Epic:** E38 ESP.
- **DoD:**
  - MotifEngine + HarmonicEngine + ScaleModulation on JUCE / SuperCollider / Faust / STK.
  - Adaptive BGM synthesis from `PerformancePlan` beat list.
- **Gate:** Music deterministic on seed. 5+ A/B engagement tests show BGM off vs on. IP-sovereign audit (no SaaS in critical path).

### Phase E — Reflection + Persistence + Narrative

- **Trigger:** (not yet specified)
- **Goal:** Self-critique + Audience Twin + memory residue.
- **Epics:** E51 CRC, E50 ACS (subset), E39 CMR, E43 NES.
- **DoD:**
  - Reflective pass produces signed counterfactual.
  - Audience-twin scoring.
  - Memory-residue ledger across sessions.
  - Narrative thermodynamic emergence.
- **Gate:** Reflective pass can flag and regenerate ≤ 3 iterations to threshold (PCDU claim #10).

### Phase F — Mythogenesis + Emotional Physics + Full 221

- **Trigger:** (not yet specified)
- **Goal:** Full matrix. Emotional physics. Search superior cinematic structures.
- **Epics:** E49 ERSE, E50 CPBR full.
- **DoD:**
  - Full 221 matrix runs end-to-end with all 8 attestations on every cell.
  - Emotional physics test (e.g., grief gravity bends light refraction curve) produces measurable render delta.
- **Gate:** 221-cell smoke. Cross-nativity identity hash claim verified across all 17 lanes (PCDU claim #11).

---

## Roadmap B — Phase M (Real Cinematic Output)

**Trigger:** `brother make cinema os real`
**Why it exists:** Phase A shipped signed receipts, but the executor leg emits a primitive scene (bare armature, no mesh, no env, 256×256, 1 frame). Phase M closes the gap between signed-receipt-validity and **watchable Krishna-Arjuna in Kurukshetra**.

| Sub-phase | Goal |
|---|---|
| **M1** | `outputs/` in `.gitignore` + repo hygiene. |
| **M2** | Real asset surface for T7 cell: Krishna + Arjuna meshes + Kurukshetra environment, signed `AssetBundle`. |
| **M3** | I1 real scene composition: import assets, 3-point cinematic lighting, cinematic camera, 1920×1080. |
| **M4** | Rigged animation: armature + shape keys + drivers. |
| **M5** | Phoneme-driven lipsync integration. |
| **M6** | Adaptive BGM + audio mix. |
| **M7a** | Blender smoke run — pause for brother's eyes. |
| **M7b** | Visual gate pass → commit + advance. |
| **M8 – M9** | Iterative refinement + UAT acceptance. |
| **M10 – M12** | Deployment prep + final seal. |

**Rules (no exceptions):**

1. No phase advance without signed receipt + charter-zero-regression gate + visual gate.
2. No `--force`, no `--no-verify`.
3. Vow-8 substitution honesty: every placeholder is declared in the receipt.
4. Each phase ends with signed receipt + `BNOS_M<n>_MSG.txt` commit message.
5. `RUN_REAL_RENDER=1` is the live-engine gate; never silently substitute a stub.
6. Charter test filter inviolable.
7. **Brother's UAT acceptance is the only authority for "real-world attractive".**
8. `outputs/` in `.gitignore` (binary hygiene).

Film #1 (the target of Phase M) is fully specified in [15_FILM_ONE_LOCK.md](./15_FILM_ONE_LOCK.md).

---

## Roadmap C — PCDU + E1–E7 AIM Ledger

**Trigger:** `proceed aim`
**Why it exists:** Brother's directive: *"our R&D has to be provable; if we do these we will definitely achieve real cinema os."* This roadmap operationalises PCDU (Persistent Content-addressed Diegetic Universe) and lands the 12-claim provability ledger.

Full claim list and falsifying tests in [19_PCDU_AIM_LEDGER.md](./19_PCDU_AIM_LEDGER.md). Highlights:

1. PCDU content-addressed DAG (write 1000 nodes, replay byte-identical, tamper-fail).
2. Procedural humanoid via bmesh + auto-skin (seed=42 cross-machine byte-identical).
3. Phoneme-driven lipsync (mouth-aperture pixel area > closed baseline).
4. Foot-IK + root-motion (60-frame walk, ankle Z variance < ε).
5. Procedural worlds via Geometry-Nodes (seed=7 byte-identical Kurukshetra PNG).
6. EEVEE on RTX 3070 1080p30 (stylized shader ≤ 90 s per 30 s @ samples=4).
7. Camera intelligence DCA (two ENS values → measurably different framing).
8. Engagement scoring (T8 kids ≠ T7 mythology RewardDensity).
9. IP-sovereign procedural BGM (raga=Yaman seed=11 → expected fundamentals).
10. Reflective Critic converges in ≤ 3 iterations.
11. Same IdentityHash across 17 nativities.
12. Real duration 20+ min (20-min render + PCDU cache ≈ 54-min wall-clock).

Auto-execute until visual gate (V1 / V3 / V4) — pause for brother's eyes | OR charter goes red | OR final deploy handshake.

---

## Roadmap D — Scene Invention Layer (SIL)

**Trigger:** `brother proceed real cinema os`
**Spec:** [12_SCENE_INVENTION_LAYER.md](./12_SCENE_INVENTION_LAYER.md).

Six deterministic, signed, reason-traced engines between `PolicyKernel.Decide(scene)` and `Renderer.Render(scene)`:

1. **Emotional Topology** (ET)
2. **Attention Physics** (AP)
3. **Symbolic VFX Language** (SVL)
4. **Soul Rhythm** (SR)
5. **Directorial Intelligence** (DI)
6. **Cinematic Discovery** (CD)

Plus Interactive Worlds (I7) + Characters That Act (I8) — see [13_INTERACTIVE_WORLDS_AND_CHARACTERS.md](./13_INTERACTIVE_WORLDS_AND_CHARACTERS.md).

---

## The final deploy handshake

When all four roadmaps have shipped, the brother authorises production deploy with **`Love you brother we achieved all our product lets proceed for deploy in production`**. Not before. Not paraphrased. Not implied.
