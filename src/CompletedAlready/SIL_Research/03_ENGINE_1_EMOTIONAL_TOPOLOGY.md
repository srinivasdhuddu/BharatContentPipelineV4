# 03 — Engine 1 · Emotional Topology (ET)

> **The first invention.** Continuous emotion as a path in a 5-D space, not a label. ODE-driven. Deterministic. Replayable.

---

## What ET answers

> *"man suddenly seen valley and rope — what feelings he should show?"*

Not "fear." A trajectory. A path. A curve in 5-D space sampled at 50 Hz across the scene duration, telling every downstream engine *exactly* what the character (and through them, the audience) must be feeling at every 20 ms.

---

## The 5-D affect space

We pick 5 channels because Plutchik / Russell / Ekman models conflict and the cinema literature converges on this minimal expressive basis:

| Axis | Range | What it measures |
|------|-------|------------------|
| `fear` | `[0, 1]` | Threat-anticipation pressure |
| `resolve` | `[0, 1]` | Will-to-act / dominance / agency |
| `awe` | `[0, 1]` | Scale / sacred / transcendent recognition |
| `grief` | `[0, 1]` | Loss / longing / memory pull |
| `anticipation` | `[0, 1]` | Forward-leaning curiosity |

**Why 5, not 8 or 12:** every axis we add doubles the dictionary size in Engine 3. 5 is enough to span 13 categories × 17 nativity lanes empirically (see calibration plan in file 13).

These five replace the EngagementKernel's 6 *engagement* axes. ET is *what the character feels*. Engagement is *what the audience feels in response*. Two different vectors. EngagementKernel scores SIL output; SIL does not score itself.

---

## The ODE (deterministic, seedless inside the kernel)

For each axis $a \in \{\text{fear, resolve, awe, grief, anticipation}\}$ over time $t$:

$$
\frac{da(t)}{dt} = -\lambda_a \cdot a(t) + \sum_{i} w_a^{i} \cdot \text{impulse}_i(t) + \eta_a(t)
$$

where:

- $\lambda_a$ — decay constant per axis (calibrated by nativity lane: e.g. `awe` decays slower in N2 Devotional than in N7 English-secular).
- $\text{impulse}_i(t)$ — beat-driven Dirac/triangle pulses. Example: beat `cliff_appears` injects `fear += 0.4 · (1 - char.resilience)` over 200 ms.
- $w_a^{i}$ — beat-to-axis coupling matrix; lives in the **Beat Lexicon** (versioned, signed).
- $\eta_a(t)$ — pseudo-random micro-fluctuation drawn from `SeedService(s, salt_ET)`; magnitude < 0.03; gives micro-tremor to otherwise flat plateaus (a master director's "small reads").

Integration: RK4, fixed-step `dt = 1/50 s = 20 ms`. Pure function. No clock. No IO.

---

## The Beat Lexicon (signed, versioned)

A YAML/JSON document listing every dramatic beat verb the system recognises, with its (axis × magnitude) impulse vector. Example excerpt:

```yaml
# beat_lexicon_v3.yaml  (signed Blake2b-256 + RSA fixture for tests)
beats:
  cliff_appears:
    impulses:
      fear:         { peak: 0.40, ramp_ms: 200, hold_ms: 100, shape: triangle }
      anticipation: { peak: 0.25, ramp_ms: 150, hold_ms:   0, shape: linear   }
    nativity_mods:
      N02_devotional: { awe: { peak: 0.20, ramp_ms: 300 } }
      N08_kids:       { fear: { peak_mult: 0.5 } }   # children: dampen
  rope_grip:
    impulses:
      resolve:      { peak: 0.55, ramp_ms: 300, hold_ms: 400, shape: bell }
      fear:         { delta: -0.10 }
  divinity_reveal:
    impulses:
      awe:          { peak: 0.85, ramp_ms: 800, hold_ms: 1200, shape: sustained_bell }
  ...
```

The Lexicon is **the part the LLM (Azure GPT or Sarvam) can help author at design time**, but it is **frozen and signed** at runtime. SIL never asks an LLM at runtime. (Rent the ideation; own the substrate.) See file 15.

---

## Determinism guarantee

```text
trajectory := ET.Solve(beats, weights, nativity, seed)
  internal RNG = SeedService(seed, salt=0x53_45 /* "SE" */)
  no IO, no clock, no env
  
hash(trajectory) is stable across machines / OS / time
```

Cache key: `H(seed ‖ beat_lexicon_version ‖ beats_canonical ‖ nativity ‖ policy_weights)`.

---

## Falsifiable test gate

Six tests per axis:

1. **Determinism** — 1000 runs same seed → identical trajectory hash. Fail any drift.
2. **Boundedness** — axis ∈ `[0, 1]` always. Saturate at clip, do not wrap.
3. **Decay** — with no impulses, axis decays mono-tonically to 0 within `5 · λ_a` seconds.
4. **Impulse fidelity** — single beat `cliff_appears` at t=1.0s produces fear peak within ±5% of lexicon spec.
5. **Nativity modulation** — N8 (kids) `fear` peak ≤ 0.5 × baseline. Confirms cultural pack works.
6. **Counterfactual gradient** — swap `cliff_appears` for `safe_path`, fear curve area must drop ≥ 60%. Confirms beats actually drive emotion.

These are Playwright-gateable as JSON-fixture comparisons. See file 13.

---

## Worked example — the valley/rope scene

Beats over 6 seconds:
```
t=0.0 — scene_start
t=1.0 — cliff_appears
t=2.4 — rope_seen
t=3.6 — rope_grip
t=4.8 — first_descent_step
t=6.0 — scene_end
```

Resulting trajectory (sampled at 0.5s for display; real output is 50 Hz):

```
t      fear   resolve  awe   grief  anticipation
0.0    0.05   0.10     0.05  0.00   0.10
0.5    0.05   0.10     0.05  0.00   0.10
1.0    0.45   0.10     0.05  0.00   0.35   ← cliff_appears
1.5    0.43   0.10     0.05  0.00   0.32
2.0    0.40   0.10     0.05  0.00   0.28
2.5    0.55   0.20     0.05  0.00   0.41   ← rope_seen (small fear spike + resolve grow)
3.0    0.60   0.30     0.05  0.00   0.45
3.5    0.62   0.55     0.05  0.00   0.40
3.6    0.52   0.65     0.05  0.00   0.35   ← rope_grip (fear drops, resolve peaks)
4.0    0.55   0.62     0.05  0.00   0.45
4.5    0.65   0.55     0.05  0.00   0.55
4.8    0.78   0.50     0.05  0.00   0.62   ← first_descent_step (fear spikes hard)
5.0    0.85   0.45     0.05  0.00   0.70
5.5    0.82   0.50     0.05  0.00   0.65
6.0    0.78   0.55     0.05  0.00   0.55
```

That trajectory is the **answer to "what feelings should he show"** — but it is also the **input to every other engine**. Attention Physics (Engine 2) uses the fear-resolve **derivative** to decide when to shift gravity wells. Symbolic VFX (Engine 3) uses the fear peak to select `cold_cast_200K`. Soul Rhythm (Engine 4) uses the resolve-plateau at t≈3.6s to insert the silence window.

The 5-D curve is the **physics** of cinema. Every other engine is a physics consumer.

---

## Connection to existing code

- Reuses `SeedService` from `src/SharedLibrary/Intelligence/Pcdu`.
- New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil.Topology`.
- New primitive: `public static class EmotionalTopologyKernel` (pure stateless static, per Rule 7).
- Reason-trace constant: `private const string Ns = "VL.cog.sil.topology";`
- Signed via `RecipeSigner` exactly as today.

---

## What is NOT in this engine

- No LLM call. ET is pure math.
- No model weights. No PyTorch. No ONNX. C# or pure Python only.
- No story understanding. ET reads beat *labels*, not free-text scripts. (LLM converts free-text to labels at design time — Engine 0, file 15.)
- No character "personality model" beyond a scalar `resilience` ∈ `[0, 1]` per character. We resist over-engineering at v0.

---

## Why this is novel

The literature has:
- Russell circumplex (valence × arousal) — 2-D, no time.
- Plutchik wheel — 8 discrete labels.
- ODE-based affective dynamics in HRI (1990s) — single-character, no cinema.
- Saliency models — spatial, not affective.

**Nobody has 5-D affect trajectory + nativity modulation + signed beat lexicon + deterministic ODE + cinema interpretation.** This is original.

Continue to file 04.
