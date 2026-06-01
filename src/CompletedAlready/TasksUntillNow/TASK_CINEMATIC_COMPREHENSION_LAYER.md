# TASK_CINEMATIC_COMPREHENSION_LAYER (CCL — BE-11)

> **Brother's directive (2026-05-22 night):** *"once video created OS should understood the visuals like how the AI is understanding are there best innovations for it some best innovation should be there for it."*
> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) (BE-11) + [`10_INNOVATIONS_BEYOND_RESEARCH.md` §18](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md).

## The structural insight (why this is real innovation, not a copy of CLIP)

Every public video-understanding system — CLIP, SigLIP, VideoMAE, V-JEPA, Gemini Video, GPT-4 Vision — has the same architecture: take pixels, run a learned encoder, get a vector, compare to something. They look at the video **like an outsider** because they have no access to how the video was made.

Bharat is different: **Cinema OS makes the video itself, and every pixel already records which kernel decided it** (the BPF reason-trace channel — see [BE-2](./TASK_BHARAT_PIXEL_FORMAT.md)). So Cinema OS has a thing no other system has: **ground-truth labels for every pixel.**

CCL exploits this asymmetry. Instead of *inferring* what is in the video, CCL **verifies** what was rendered against the system's own kernel-recorded intent. The output is not a caption; it is a signed `VerificationReport` proving the video did what it tried to do, or — if not — emitting a signed refusal with the exact drift location.

**The video understands itself by construction.** That sentence is the patent surface.

## Architecture

```
                                  RenderedVideo (H.264/AV1 master)
                                          │
                                          ▼
                       ┌──────────────────────────────────┐
                       │  CclPixelDecoder                 │
                       │  - decode frames                  │
                       │  - run small deterministic vision │
                       │    primitives (no LLM)            │
                       └────────────────┬─────────────────┘
                                        │   PerFrameFeatures
                                        ▼
       BPF reason-trace tiles  ──▶  ┌──────────────────────────────────┐
       AAD TasteVector intent  ──▶  │  CclVerifier  (pure-static)      │  ──▶  VerificationReport
       E37 DCA prediction      ──▶  │  - attention fidelity check       │       (signed; per-axis verdicts)
       A16 viseme contract     ──▶  │  - lipsync fidelity check         │
       PCDU sibling tree       ──▶  │  - rasa-delivery fidelity check   │
                                    │  - continuity fidelity check      │
                                    │  - no-illusion attestation check  │
                                    └──────────────────────────────────┘
```

## Scope

### 1. Five verification axes (each a sealed-record verdict, each independently signed)

| Axis | Ground truth source | Vision primitive (deterministic) | Pass criterion |
|---|---|---|---|
| **Attention fidelity** | E37 DCA `AttentionVector` per frame | Spectral saliency (Itti-Koch '98 style — closed-form, no learned weights) | Re-computed saliency peak within `ε_xy` of predicted attention well, ≥80% of frames. |
| **Lipsync fidelity** | A16 viseme contract per dialogue frame | Mouth-region bounding box (from BPF reason-trace) + closed-form viseme classifier on lip pixels | Predicted viseme matches contract viseme on ≥95% of dialogue frames within ±1 frame. |
| **Rasa-delivery fidelity** | AAD `TasteVector.RasaDominanceWeights` + `PaletteSkew` | Mean colour temperature, motion energy (frame diff norm), cut tempo | Each statistic within ±σ of the rasa's brother-locked mean (table in `ccl-v0/rasa-statistics.json`). |
| **Continuity fidelity** | `Character.NodeId` per scene from PCDU | Lightweight character-region signature (avg HSL + silhouette moments, NOT a face embedding network — keeps it license-clean and deterministic) | Same `Character.NodeId` across cuts has signature distance < threshold; different IDs have distance > threshold. |
| **No-illusion attestation fidelity** | The 8-attestation list from A15 NoIllusion auditor | For each attestation, a closed-form pixel-test (e.g., "no physically-impossible shadow direction") | Every attestation verifiable from pixels; any failure → signed refusal. |

### 2. Why "closed-form vision primitives" and not "small CNN"

Every vision primitive in CCL is a *fixed analytical operation* (FFT, IIR filter, integral image, optical-flow Lucas-Kanade closed-form, HOG signature). Reasons:

1. **Deterministic** — no learned weights → no model-version drift, no GPU non-determinism.
2. **License-clean** — no upstream pretrained weights with murky training data.
3. **Replayable** — same video → byte-identical `VerificationReport`.
4. **Falsifiable** — every verdict has a hand-readable mathematical justification, not "the network said so".

This is the same discipline as the CIL constraints (privacy budget, signed weights, replayable inference cache) but applied to a domain where we can avoid learned weights entirely. **If the cinema engine is deterministic, its self-audit must be deterministic too.**

### 3. Types

- `VerificationAxis` enum — `Attention | Lipsync | Rasa | Continuity | NoIllusion`.
- `AxisVerdict` sealed record — `(Axis, Pass, ScoreF32, DriftFrames[], ReasonTraceTag)`.
- `VerificationReport` sealed record — `(VideoNodeId, AxisVerdict[], OverallPass, Seed, BundleHash, Signature)`.
- `CclPixelDecoder` pure-static — frame extractor, deterministic FFmpeg flags (`-vsync 0 -copyts`).
- `CclVerifier` pure-static — `Verify(video, bpf, intent) → VerificationReport`.

### 4. Reason-trace contract

> **Ns convention reconciliation (2026-05-28, Tier 1.1):** Shipped code uses `cinema.ccl.<axis>` (e.g. `cinema.ccl.verifier`, `cinema.ccl.report`, `cinema.ccl.gate`) to match the Cinema-runtime convention used by every other shipped substrate (`cinema.bal`, `cinema.bpf`, `cinema.aad`, `cinema.ras`, `cinema.cas`, `cinema.trg`, `cinema.antaranga`, `cinema.bse`, `cinema.bu`, `cinema.kvl`, `cinema.pcdu`, `cinema.dw`). The earlier `VL.ccl.<axis>` draft is superseded. `VL.cog.*` remains reserved for VideoLab cognitive kernels.

Every `AxisVerdict.ReasonTraceTag` includes namespace `cinema.ccl.<axis>` and the specific drift coordinate(s). Example:

```
cinema.ccl.attention: scene=S07_03 frame=144
  predicted_peak=(412, 318)
  observed_peak=(589, 322)
  drift=177px (threshold=120px) → FAIL
```

### 5. What CCL **explicitly does not do**

- It does **not** generate captions. (We don't need them.)
- It does **not** run an LLM. (No probabilistic narrator anywhere in the audit loop.)
- It does **not** use CLIP/SigLIP/Gemini. (They are encoders; we already have ground truth.)
- It does **not** produce a "quality score" on a 1-10 scale. (Per-axis pass/fail with drift locations is the *correct* form for an audit.)

## Definition of Done

- All five axes implemented as pure-static verifiers with `Ns = "cinema.ccl.<axis>";` echoed.
- `VerificationReport` round-trips signature verification.
- Determinism gate: same `(video, bpf, intent)` → identical report bytes across 1000 reruns.
- Counterfactual gates: deliberately corrupt one frame's attention well → CCL flags it on the exact frame; deliberately desync one viseme → CCL flags it; deliberately swap a character's signature mid-scene → CCL flags it.
- Film#1 end-to-end: after T720 render, CCL produces a signed `VerificationReport` attached as a sibling PCDU node to the film.

## Falsifying gates

- **G-CCL1:** Determinism — 1000 reruns → identical report hash.
- **G-CCL2:** True-positive — injected attention drift on frame N → CCL flags frame N (precision ≥ 0.95 on a 100-frame stress test).
- **G-CCL3:** True-positive — desynced viseme → CCL flags it within ±1 frame.
- **G-CCL4:** Continuity — swap character HSL signature mid-scene → CCL flags the cut.
- **G-CCL5:** No-illusion — inject a physically-impossible shadow direction → CCL flags it; signed refusal emitted.
- **G-CCL6:** No false alarms on the brother-approved Film#1 master (zero failures on a clean render).
- **G-CCL7:** No LLM call sites anywhere in the verifier (grep gate in CI).

## Dependencies

- [TASK_BHARAT_PIXEL_FORMAT.md](./TASK_BHARAT_PIXEL_FORMAT.md) — BPF reason-trace tiles (ground truth source).
- [TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md](./TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md) — AAD intent.
- [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md) — E37 DCA `AttentionVector`.
- [TASK_NOILLUSION_AUDITOR.md](./TASK_NOILLUSION_AUDITOR.md) — A15, the 8-attestation list.
- [TASK_MULTILINGUAL_LIPSYNC_CONTRACT.md](./TASK_MULTILINGUAL_LIPSYNC_CONTRACT.md) — A16 viseme contract.

## Phase

E. Trigger phrase: `brother proceed comprehension`.

## Honesty marker

CCL is the first time anyone has written a *closed-form* video understander — because nobody else has the kernel-recorded ground truth that makes closed-form feasible. The discipline cost is real: we cannot fall back on a pretrained CNN even once, or the determinism + license cleanness collapses. Status: **not started**.

## Why no public system does this

Every video-understanding paper of the last 5 years (CLIP, SigLIP, MaskFeat, VideoMAE, V-JEPA, InternVideo, VideoChat, Gemini-Vision) operates on pixels alone because **their training data is internet-scraped video with no kernel-decision ground truth**. They had no choice but to learn it. We have a choice: we built the video, we have the kernel labels, and we can verify rather than infer. **This inversion is the patent surface.**
