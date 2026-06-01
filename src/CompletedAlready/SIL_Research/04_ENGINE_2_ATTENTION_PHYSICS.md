# 04 — Engine 2 · Attention Physics (AP)

> **Where the audience eye MUST land each frame.** A gravity-field over the 2-D frame, computed from emotional-topology derivatives + scene salience + intentional storytelling cues. The audience does not look — they are *pulled*.

---

## The intuition

When you watch a Spielberg shot, your eye is already where the next emotional beat will hit, *one frame before it hits*. That is not accident. It is **gravity** — the director has placed mass (light, focus, motion, character gaze) such that your saccade is inevitable.

We formalise this as a **scalar gravity-field** $G(x, y, t)$ over the frame, where higher values pull harder. Then we extract **gravity-wells** — local maxima — and let the director (Engine 5) pick one well per beat as the "must-land" anchor.

This is **Attention Physics**.

---

## The gravity-field equation

$$
G(x, y, t) = \underbrace{B(x, y, t)}_{\text{bottom-up}} \cdot \underbrace{T(x, y, t)}_{\text{top-down}} \cdot \underbrace{E(t)}_{\text{emotional pressure}}
$$

### Bottom-up term $B$

Classic Itti-Koch saliency, computed deterministically from rendered (or pre-rendered proxy) frame:
- Luminance contrast (centre-surround)
- Color contrast (red-green, blue-yellow opponent)
- Orientation contrast (Gabor-like)
- Motion magnitude (optical-flow proxy)
- Face/eye detector (deterministic Haar-like, not ML)

All weighted into a single `[0, 1]` map per frame. Deterministic given pixels.

### Top-down term $T$

Story-driven priors:
- Speaking character → +0.3 around their mouth
- Object referenced by current beat (`rope_seen` → rope mesh's 2-D bbox) → +0.5
- Character gaze direction → linear ramp from eye to gaze-target
- Pre-beat **lead-look** (we want the audience to look 0.3-1.0 s before the character does) → top-down bump applied with negative lead

### Emotional pressure scalar $E(t)$

This is the **invention**. We modulate the whole field by the **rate of change of the emotional trajectory** from Engine 1:

$$
E(t) = 1 + \alpha \cdot \left\| \frac{d\vec{a}(t)}{dt} \right\|_2
$$

When emotion is changing fast (fear spiking, awe blooming), attention contracts — the field gets sharper, wells become deeper, the audience eye is forced. When emotion is steady, attention diffuses — wells flatten, the eye is allowed to wander (a hand-off moment).

This is the formal expression of **"emotion drives where the eye goes."** Nobody has written it down before.

$\alpha$ is a calibrated constant per nativity lane (devotional N2 wants more emotion-driven contraction; explainer N9 wants less).

---

## Gravity-wells

After computing $G$ per frame at a 16×9 grid (low-res, deterministic), we extract local maxima with non-maximum suppression. Each well has:

```jsonc
{
  "well_id": "knuckles_S07_01",
  "anchor_object": "krishna.left_hand.knuckles",  // or null if pure bottom-up
  "x_norm": 0.43,                                  // 0..1 frame coords
  "y_norm": 0.58,
  "depth_norm": 0.81,                              // G(x,y) at the local max
  "lifetime_ms": [1200, 2400],                     // when well exists
  "rival_well_delta": 0.23                         // depth of next-best
}
```

---

## The "suspense pressure" / "curiosity gravity" formalisms

These are not metaphors. They are computable scalars per shot:

| Concept | Formal definition |
|---------|-------------------|
| **Suspense pressure** | $P_s = \int_{t_0}^{t_1} \|\nabla_t a_\text{fear}\|^2 \cdot G_\text{well}(t) \, dt$ — energy in the fear-rate weighted by well depth |
| **Curiosity gravity** | $\gamma_c = a_\text{anticipation}(t) \cdot D(\text{well, frame-edge})$ — anticipation pulls toward off-screen wells |
| **Anticipation decay** | $\tau_a = a_\text{anticipation} \cdot e^{-(t - t_\text{last impulse})/\tau_n}$ where $\tau_n$ varies by nativity |
| **Emotional momentum** | $\vec{p} = \int \vec{a}(t) \, dt$ — running integral of affect; conductor uses it to avoid whiplash |

All four are deterministic functions of Engine 1 output. All four are reason-traced. All four are testable.

---

## How AP serves the conductor (Engine 5)

For each shot the conductor asks AP: *"Given this Δ in emotional topology, which well should the next shot lead with?"* AP answers with:

1. Ranked list of wells, by `depth × lifetime × emotional_alignment`.
2. **Lead-look recommendation**: which well to plant attention on **before** the character looks. (The rope-creak-hard-pan from file 01 = AP recommends planting attention right-of-frame 1.0s before character glances down.)
3. **Hand-off plan**: when current well dies and next is born; constrains cut timing for the editor.

---

## Worked example — valley/rope shot S07_01 (3.6s grip beat)

At t=3.4s, Engine 1 says: `resolve` is climbing fast (`+0.4/s`), `fear` is dropping (`-0.2/s`). $E(t) = 1.7$ — field is contracting.

Bottom-up + top-down candidates:
- Face (top-down +0.3 + face-detector +0.2 = 0.5 raw)
- Knuckles (top-down +0.5 from beat `rope_grip` + bottom-up rim-light = 0.65 raw)
- Rope itself (bottom-up motion = 0.3 raw)

After $E(t) = 1.7$ amplification:
- Face: 0.85
- Knuckles: 1.11 → clipped 1.0
- Rope: 0.51

**Knuckles wins.** Conductor receives `well = knuckles` with `rival_delta = 0.15` (face is the runner-up). Lead-look: AP recommends planting on knuckles at t=3.0s (600 ms before grip beat). That becomes the dolly-in cue in the DirectionPlan.

This is **why the dolly goes to knuckles, not face**. Computed. Reasoned. Replayable.

---

## Falsifiable test gate

1. **Determinism** — identical seed/scene → identical well sequence.
2. **Eye-tracking validation (offline)** — pre-recorded human eye-tracks on hand-authored Cinema OS shots; AP-predicted wells score AUC ≥ 0.78 vs baseline Itti-Koch 0.62.
3. **Emotional contraction** — synthetic high-`||da/dt||` frame produces field with peak-to-mean ratio ≥ 2.5× vs flat-emotion frame.
4. **Lead-look ordering** — for 50 fixture beats, AP plants well-lead-time ≥ 200 ms before character gaze in 92%+ cases.
5. **Counterfactual** — disabling top-down term collapses AP to bottom-up; on the valley scene, well-selection diverges in 70%+ shots from the full model. (Confirms top-down matters.)

---

## Determinism note

The bottom-up term needs *pixels*. SIL runs **before** the renderer. Two options:

**Option A (chosen for v0):** Use the **proxy frame** — a low-res deterministic preview render produced by a stripped-down Blender pass (no shaders, no GI, just silhouettes + light positions + face/eye landmarks). Proxy is bit-deterministic from scene PCDU + seed. AP runs on proxy.

**Option B (deferred to v1):** Run AP twice — once on proxy for DirectionPlan, once on final pixels for post-render audit. Audit drift becomes a metric.

---

## Connection to existing code

- New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil.Attention`.
- New primitive: `public static class AttentionPhysicsKernel`.
- Reason-trace: `Ns = "VL.cog.sil.attention"`.
- Consumes `EmotionalTopologyKernel.Solve` output.
- New small Blender script for proxy frame generation (deterministic, no shaders).

---

## What is NOT in this engine

- No deep-learning saliency model. We will not depend on PyTorch / ONNX at runtime. (Optional: a learned saliency model trained offline can fine-tune $B$ weights, but the weights themselves are signed scalars, not a network.)
- No real-time gaze tracking. AP predicts; it does not observe.
- No camera selection. AP says "the well is *here*." The conductor decides whether to dolly, cut, pan, or rack-focus. Different concern.

---

## Why this is novel

Saliency literature stops at $B$. Story-driven attention literature stops at $T$. **The $E(t)$ multiplier — emotional pressure contracting attention — is original.** And the lead-look formalism (negative-time planting) is original. And running the whole thing deterministically with signed cache keys is original.

Continue to file 05.
