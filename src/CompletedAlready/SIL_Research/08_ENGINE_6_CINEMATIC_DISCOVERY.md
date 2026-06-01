# 08 — Engine 6 · Cinematic Discovery (CD)

> **Self-evolving craft.** The engine that **invents** new TechniqueTokens (or new combinations) and promotes the winners into a new signed dictionary version. Runs OFFLINE, behind a Charter trigger. Never modifies a live dictionary.

---

## Why this engine exists

Engine 3 (SVL) has a finite, signed dictionary. Without CD, the dictionary never grows — the system replays known cinema. That makes us very good, but not **the discoverer**.

The critique demanded *"self-evolving cinematic craft."* CD is the answer.

---

## How CD respects determinism (the critical part)

CD **never runs during a user request.** It is a research kernel. It runs:

- On dedicated `cd-research-*` PCDU subtrees, never on production scene PCDUs.
- Behind charter trigger (default off; explicit "go" required from brother).
- With its own seed namespace (`SeedService(s, salt_CD)` distinct from runtime SIL seeds).
- Producing **only one output** — a new signed `svl-v{N+1}.json` dictionary file at a versioned path. Existing plans cached under `svl-v{N}` continue to replay forever.

Production code is unaware CD exists until `dictionary_version` is bumped in a SIL bundle release. Determinism contract preserved 100%.

---

## What CD actually does

```
LOOP per research session (offline):

  1. Sample a fixture scene from a curated 30-scene corpus (covers
     T1..T13 × representative N_y).
     
  2. Pick a target affect-delta to amplify (e.g. "increase fear-uplift
     by 10% in T7 hero-shot shots without inflating BGM").
     
  3. Generate candidate TechniqueTokens by ONE of:
       (a) Token-mutation: take an existing token, perturb a parameter
           (intensity, ramp, lens_mm, kelvin_offset) within bounded
           ranges. Deterministic from CD seed.
       (b) Token-composition: combine two existing compatible tokens
           into one named composite.
       (c) LLM-assisted ideation (OPTIONAL, rented, design-time only):
           Azure GPT proposes a token spec given a brief; the spec is
           parsed, schema-validated, and added to candidate pool.
           NEVER called at runtime; only during CD research session.
           
  4. For each candidate, generate a `DirectionPlan` variant on the
     fixture scene with the candidate injected. Render a low-cost
     proxy via Blender (the same proxy used in AP).
     
  5. Score each variant by:
       - EngagementKernel composite score
       - (Optional) VLM critic (Azure GPT-4V) rates "cinematic quality"
         and "novelty". Rented, design-time only.
       - Cliché-tax: penalise candidates very similar to existing tokens.
       
  6. Take top-K candidates that beat baseline by ≥ ε (default 0.05
     composite uplift). Add them to a draft new dictionary.
     
  7. After M scenes processed (default M=30), freeze the draft, sign
     it, version-bump to `svl-v{N+1}`, write the file, write a
     promotion-report PCDU describing what changed and why.

  8. Brother reviews the promotion-report. Trigger `bump svl
     dictionary to v{N+1}` promotes it into SIL bundle config; new
     production runs use it.
```

---

## The promotion-report PCDU

Every dictionary bump produces a signed report:

```jsonc
{
  "type": "SvlDictionaryPromotionReport",
  "from_version": "svl-v23",
  "to_version":   "svl-v24",
  "promoted_tokens": [
    {
      "id": "rope_creak_phase_lock_to_breath",
      "kind": "composite",
      "parents": ["foley_rope_creak_lead_1000ms", "breath_lock"],
      "tested_on_scenes": ["T7-S07", "T7-S15", "T13-S03"],
      "mean_engagement_uplift": 0.083,
      "novelty_score": 0.72,
      "cliché_tax_initial": 0.0
    },
    ...
  ],
  "deprecated_tokens": [
    {
      "id": "warm_dread_cast",
      "reason": "cliché_tax > 0.85 over 6 reels; outperformed by cold_cast_200K consistently",
      "replacement": "cold_cast_200K"
    }
  ],
  "research_session_id": "cd-2026-06-research-007",
  "seed_namespace": "cd.svl",
  "produced_at_utc": "2026-06-15T00:00:00Z",
  "sig_blake2b256": "..."
}
```

This is **the audit trail of cinematic invention.** Every new technique we discover is signed, dated, justified, and reversible.

---

## Falsifiable test gate

1. **CD cannot run at runtime** — a unit test asserts that `CinematicDiscoveryKernel` cannot be invoked from any code path reachable from `SilRequest.Handle()`.
2. **Dictionary monotonic** — `svl-v24` is a strict superset OR labelled-deprecation of `svl-v23`. No silent drops.
3. **Replay invariance** — a `DirectionPlan` produced under `svl-v23` continues to verify under `svl-v23` after `svl-v24` is published.
4. **Promotion uplift** — every promoted token has documented ≥ 5% composite engagement uplift on ≥ 3 fixture scenes.
5. **Determinism** — CD research session is replayable from session seed.
6. **No live LLM** — production SIL has no network egress; verified by a sandbox test.

---

## Connection to existing code

- New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil.Discovery`.
- New kernel: `public static class CinematicDiscoveryKernel`.
- Reason-trace: `Ns = "VL.cog.sil.discovery"`.
- Reads from a separate `cd-research/*` PCDU subtree.
- Writes only versioned dictionary files + promotion reports.
- Optional Azure GPT / GPT-4V calls **are explicit and budget-gated** per OWN3D Law 18 pattern — same Cost Guardian: `ALLOW_EXTERNAL_GPU=false` by default, requires brother's explicit approval per session.

---

## What CD is NOT

- Not a runtime "creative engine." It is a periodic research kernel.
- Not autonomous. Every dictionary bump requires brother's explicit promotion trigger.
- Not unbounded. Token parameters live within schema-defined ranges. CD cannot invent a new schema; only new token instances. (Schema evolution is a future phase, gated separately.)
- Not GAN/RL. No model training in v0. Token mutation is parametric perturbation; composition is union with conflict-check; ideation is LLM-design-time.

---

## Why this is the answer to "emergent cinema research layer"

The critique demanded:

> *The system experiments: What if silence lasted longer? What if camera stayed distant? What if particles moved slower? What if environment reacted emotionally? Then measures: engagement, emotional resonance, tension. That becomes self-evolving cinematic craft.*

CD does this exact thing, **but inside the determinism contract**:
- Experiments live on a parallel PCDU subtree (never disturb production).
- Measurements are EngagementKernel composite + (optional) VLM critic.
- Promotions are versioned, signed, reversible.
- Brother is always the human gate.

That is self-evolving craft without losing scientific rigour.

Continue to file 09.
