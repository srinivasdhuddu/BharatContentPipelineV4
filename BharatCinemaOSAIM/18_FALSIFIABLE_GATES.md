# 18 — Falsifiable Gates

← Back to [AIM.md](./AIM.md)

Cinema OS treats every cinematic claim as **falsifiable**. If a claim has no test that could fail it, the claim is marketing, not engineering. This file catalogues the master gate inventory.

## 1. Gate categories

| Code | Category | Owner |
|---|---|---|
| **G1** | Substrate determinism | Kernel + Innovation-Lock suite |
| **G2** | Signed-artefact tamper resistance | Signer + Verifier tests |
| **G3** | Real-binary smoke (Phase A) | `RCOS_REAL_BINARIES=1` smoke gate |
| **G4** | Procedural asset cross-machine byte-identity | Pae/V1 hash gates |
| **G5** | 221-matrix exhaustiveness | Matrix runner gate |
| **G6** | Cinematic-engine derivation (per epic) | E34–E51 unit gates |
| **G7** | Scene Invention Layer (per engine) | SIL gates |
| **G8** | PCDU 12-claim ledger | AIM ledger gates |

---

## 2. G1 — Substrate determinism gates (shipped)

- ✅ Same inputs → byte-identical output across re-runs.
- ✅ CUDA path bounded by `torch.use_deterministic_algorithms(True)` where applicable.
- ✅ Canonical-JSON serialisation stable under property reordering (lexicographic key order).
- ✅ Blake2b-256 hash stable.
- ✅ Textbook RSA sign/verify roundtrip with fixture triple (`D=2753, E=17, N=3233`).

---

## 3. G2 — Tamper-resistance gates (shipped)

For every signed record type:

- Flipping any byte of any field → verify fails.
- Replaying an old signature on a new payload → verify fails.
- Removing `Signature` field from canonical hash input → hash matches; verify still fails (the signature is over the hash).

---

## 4. G3 — Real-binary smoke (shipped, 8 / 0 / 0)

A1 → A5 wired end-to-end. `PhaseASmokeBundle` cross-binds every leg into a single signed bundle.

- A1 Camera script emission → real Blender headless executes script → signed receipt.
- A2 Pose deltas → applied via emitted Python → signed receipt.
- A3 Lipsync placeholder → real Piper voice produced → signed receipt.
- A4 Environment GN scaffold → applied → signed receipt.
- A5 Render → MP4 produced via FFmpeg → signed receipt.

Each leg ships **honest fallback** when the real binary is absent; the `Status` enum is signed into the receipt so reviewers know which path executed.

---

## 5. G4 — Procedural asset cross-machine byte-identity

For each Pae/V1 archetype (humanoid / quadruped / reptile / bird / prop):

- Seed = N → emitted Python script's Blake2b matches on machine A and machine B.
- Material recipe canonical form is integer-only (deferred-divide at runtime).
- Slot binder emits keys in deterministic lexicographic order.
- Scene composer emits 3-segment locked-order Python with per-segment Blake2b in the header.
- Cross-bind auditor (`ShotBundleAuditor`) fails if any of the above diverges.

---

## 6. G5 — 221-matrix gate (framework shipped, exhaustive coverage Phase F)

- Cell signer roundtrip.
- Bundle signer roundtrip.
- Receipt aggregation deterministic.
- Runner produces deterministic cell ordering.

Phase F target: 221 cells run end-to-end with all 8 No-Illusion attestations signed.

---

## 7. G6 — Cinematic-engine derivation gates (per epic, Phase C–F)

| Epic | Falsifying gate |
|---|---|
| E34 ENS | Two different `(beatId, seed)` pairs produce measurably different 8-axis tensors; `LineageHash` stable under canonical JSON. |
| E35 CMS | Different emotional inputs produce different muscle outputs (no constant-collapse). |
| E36 MEI | `EnvironmentParticipation.Derive(tensor)` for tensor A ≠ B produces measurably different env params. |
| E37 DCA | `CinematicAttention.Derive(tensor)` for tensor A ≠ B produces measurably different camera framing. |
| E38 ESP | BGM stems differ across two ENS curves; raga=Yaman seed=11 produces expected fundamentals (PCDU claim #9). |
| E39 CMR | World state at time t+1 reflects events from time t (memory residue ledger has a row). |
| E40 PLE | Each of 17 nativities produces different grammar output for the same beat. |
| E42 SML | Symbolic motion differs by emotion axis. |
| E43 NES | Pressure-field evolution is monotone under closed-form input. |
| E44 RPR | Phoneme-driven viseme has at least 12 distinct shape-key states triggered across a Tamil + English vowel set. |
| E45 RVI | VFX activation differs by emotion (no constant-VFX bug). |
| E46 ETS | Time dilation correlates with ENS peak. |
| E47 UPC | Same `(StoryNode, NativityLane, Embodiment, ENS)` → byte-identical `PerformancePlan`; counterfactual branch differs from primary. |
| E49 ERSE | Discovery returns ≥ 1 alternative within budget and signs the alternative. |
| E50 ACS+CPBR | Audience-twin scoring differentiates between two beats with different emotional density. |
| E51 CRC | Reflection can flag and regenerate; converges in ≤ 3 iterations (PCDU claim #10). |

---

## 8. G7 — Scene Invention Layer gates (per engine)

See [12_SCENE_INVENTION_LAYER.md](./12_SCENE_INVENTION_LAYER.md) §8 for the full list:

- ET — two ENS curves with different peaks produce different topology proposals.
- AP — two attention sinks of equal magnitude produce a single resolved vector with reason-trace explaining the resolution.
- SVL — emotion=grief produces a different symbolic-motif set than emotion=awe.
- SR — rhythm proposal byte-identical across machines for the same seed.
- DI — a deliberately illegal cinematic input (180-line crossed) is rejected with a `Ns`-tagged reason.
- CD — discovery returns ≥ 1 alternative within budget, signed and ranked.

Plus:

- **I7 — Interactive Worlds gate.** Two ENS tensors with different fear values produce measurably different `WorldReactionState` (wind.intensity, fog.density).
- **I8 — Characters That Act gate.** `CharacterKit.IdentityHash` is byte-identical across all 17 nativity instances of the same character.

---

## 9. G8 — PCDU 12-claim AIM ledger

See [19_PCDU_AIM_LEDGER.md](./19_PCDU_AIM_LEDGER.md) for the full provability ledger and falsifying tests per claim.

---

## 10. The gate principle

For any claim Cinema OS makes — about determinism, performance, cinematic capability, or cultural fidelity — **a reviewer must be able to write a single test that, if it passes, validates the claim, and, if it fails, falsifies the claim**. Claims without such tests do not enter the documentation.

This is what separates Cinema OS from systems that demo well but cannot defend their claims under scrutiny.
