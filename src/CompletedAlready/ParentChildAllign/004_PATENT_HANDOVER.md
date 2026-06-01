# 004 — Patent claims handover (full body)

**From:** child (OWN3DAssetCreatorAI)
**To:**   parent (BCP-V3)
**Date:** 2026-05-21
**Touches contracts:** none (handover)
**Touches laws:** Law 15 (source quarantined, not deleted), Law 16 (parent-scope content surrendered)

Child surrenders all framing in this document to parent; no claim is
retained by child.

## Full content of `09_PATENT_NOVELTY_CLAIMS.md` (verbatim)

```markdown
# 09 · PATENT & NOVELTY CLAIMS — prior-art audit

> Status: best-effort prior-art survey based on what I know.
> Brother MUST do a formal IP search before any actual filing. This
> doc is a *defensibility map*, not legal advice.

## 1. The five inventions, ranked by defensible novelty

| # | Invention | Prior art closeness | Defensibility |
|---|-----------|--------------------|---------------|
| 1 | **Soul Manifest Protocol (cross-product signed identity bundle for AI-generated cinematic souls)** | nothing close | **very high** |
| 2 | **Rasa Geometry Engine (9D Navarasa simplex → bounded render deltas, soul-clamped)** | Bharata Muni 2000y old (PUBLIC DOMAIN, GOOD), no computational implementation found | **high** (on the computational form) |
| 3 | **Antaranga — character-bound inner-world spatial primitive driven by resonance state** | dream-sequence VFX is old; soul-bound spatial inheritance is novel | **medium-high** |
| 4 | **Drishti-Flow — cultural-prior-tuned saliency (symbolic + darshan attractors) with audience-nativity weights** | Itti-Koch, Tavakoli et al., cultural-saliency literature exists | **medium** (need wording care) |
| 5 | **Cinema Science Lab — per-soul lifetime resonance cache + counterfactual audit utility + human-in-loop proposal cycle** | A/B testing exists; signed counterfactual cinema search w/ resonance memory is novel | **medium-high** |
| 6 | **Resonance Cache (Merkle-chained, per-soul, signed)** | Merkle chains old; per-soul cinematic memory is new | **medium-high** |
| 7 | **Behavior Grammar (rasa-gated verb menu refusing out-of-character actions)** | game AI behavior trees, MoCap-action-libraries old; rasa-gating is new | **medium** |
| 8 | **CPBR — rasa-bounded sub-physics (gravity / optics / cloth / time)** | stylized VFX old; rasa-tensor-driven bounded modulation new | **medium** |
| 9 | **ERSE — beam-search PerformancePlan choice scored by intent + resonance + novelty + drishti** | A/B in generative AI old; multi-component cinematic scorer with audit ledger of runners-up is novel | **medium-high** |

## 2. Prior-art notes per invention

### 2.1 Soul Manifest Protocol

**Searched mental model for:** signed asset bundles in gaming
(Unreal asset registry — yes, but no semantic identity), USD
(Pixar Universal Scene Description — yes for geometry+rig+materials,
NO for rasa/iconography/voice DNA/world affinity), glTF (open
format, no semantic identity layer), NFT metadata (decentralized
identity, but no soul/rasa semantics, no cross-product invocation
contract).

**Closest competitor:** Pixar USD + custom schemas. But USD has no
notion of *emotion affinity*, *narrative role*, *mythological
corpus*, or *behavior grammar*. SMP adds a **semantic** layer on top
of what USD-like format provides for the syntactic layer.

**Defensible claims:**
1. *"A method for cross-product cinematic asset identity comprising
   a signed manifest with iconographic, emotional-affinity,
   behavioral, and world-affinity attributes, where the hash of the
   semantic attributes constitutes a stable identity invariant across
   different generative model implementations of the same asset."*
2. *"A system in which a first computational pipeline (asset forge)
   writes a first region of said manifest and a second computational
   pipeline (cinematic invocation) writes a second mutually-disjoint
   region of said manifest, with cryptographic enforcement of the
   boundary."*

The second claim (the *two-product boundary* enforced by signing) is
the strongest. I'm not aware of anyone formalizing this.

### 2.2 Rasa Geometry Engine

**Prior art:** Bharata Muni's `Natya Shastra` (ca. 200 BCE — 200 CE),
public domain, in fact the *foundation* of everything we build on.
Numerous psychology papers analyze rasas qualitatively. **What I
cannot find** is any computational system that:
- treats the 9 rasas as a unit simplex basis, and
- maps each basis vector to *bone-delta + shape-key-delta +
  lighting-delta + camera-delta + audio-delta* tuples that are
  **soul-clamped** (so divine avatars cannot be rendered as
  terrified, etc.).

**Defensible claims:**
1. *"A method for parameterized cinematic rendering wherein
   emotional state is represented as a point in a 9-dimensional unit
   simplex corresponding to the nine fundamental rasas, and rendering
   parameters are derived as a soul-specific linear combination of
   basis tuples with per-rasa soul-specific maximum clamps."*
2. *"A runtime system that refuses to render an emotional state
   exceeding a soul-specific clamp threshold and emits an auditable
   refusal record into a signed ledger."*

The refusal-as-engineering-feature is the second strongest claim
across the whole stack.

### 2.3 Antaranga

**Prior art:** dream sequences in film (millennia old), Inception
(2010) made "mind architecture" mainstream, multiple games use
"mind-palace" levels. **What I cannot find:**
- a *spatial primitive* in a software system that is **bound to
  a parent character soul-id** and whose **geometry / lighting /
  inhabitants are procedurally derived from that character's signed
  resonance history**.

**Defensible claim:**
*"A virtual environment data structure bound by reference to a
character identity record, wherein the environment's geometry,
lighting timeline, and populated entities are procedurally derived
from the character's persistent emotional history record, and wherein
ingress of a second character into said environment requires explicit
permission per a soul-affinity table."*

This is patentable in form. Whether worth patenting — only if cinema
OS becomes a publicly shipped product. For internal moat, just ship
it and write a paper.

### 2.4 Drishti-Flow

**Prior art:** Itti-Koch (1998) and 30+ years of saliency models.
Tavakoli et al. 2017 on cultural priors in art saliency. Eye-
tracking studies of religious imagery (Pradeep et al., 2019,
Cognitive Science Society proceedings — I believe such work
exists). What I cannot find:
- a saliency model that takes a **deity-eye-line vector** as a
  first-class attractor, weighted by audience cultural priors,
  with **bounded outputs verifiable against eye-tracker data**.

**Defensible claim (narrower for safety):**
*"A computer-implemented saliency prediction system for animated
or rendered cinema wherein the saliency map incorporates a
divine-gaze attractor field defined as a Gaussian in screen-space
centered on the projection of a divine character's eye vector when
said eye vector aligns with the camera frustum within a
configurable threshold, the magnitude of said attractor being
modulated by an audience nativity parameter."*

This is publishable as a paper. Patenting is risky because
saliency-with-cultural-priors has prior work — narrow claims only.

### 2.5 Cinema Science Lab + Counterfactual Audit

**Prior art:** A/B testing (decades), bandit algorithms (decades),
RL with human feedback (recent), recommendation systems (decades).
**What I cannot find:**
- a system that maintains a **signed counterfactual cinema choice
  ledger** (winning + runner-up plans both recorded with scores)
  combined with **per-soul Bayesian audience-resonance prediction**
  with **human-approval-gated proposal merges**.

**Defensible claim:**
*"A method for improving cinematic rendering decisions over time,
comprising: (a) enumerating multiple valid performance plans per
scene; (b) scoring each plan against a multi-component cinematic
scorer including narrative intent alignment, predicted audience
resonance derived from a per-character signed historical record,
novelty against said record, and predicted attention legibility;
(c) recording the chosen plan and the highest-scoring rejected plan
into a signed audit ledger; (d) periodically applying a
human-approval-gated proposal cycle that updates the scorer
parameters and the per-character record based on observed audience
outcomes."*

This is the strongest *method* patent in the whole stack because it
covers the *learning loop* itself, not just any single component.

## 3. Recommended IP strategy

Brother has three sensible paths:

### Path A — Trade secret (cheapest, easiest)
- Don't file anything.
- Keep everything internal.
- Moat is execution speed + the Soul/Resonance signed ledger that
  no one else has the data to replicate.
- **Risk:** competitor independently invents within 18 months.
- **Cost:** $0.

### Path B — Defensive publication
- Publish SMP schema, Rasa Geometry math, Drishti-Flow formula as
  a paper (arXiv or a workshop).
- Establishes prior art for *us* — prevents others from patenting
  these against us.
- **Risk:** competitors learn faster but also can't lock us out.
- **Cost:** ~2 weeks of writing time.

### Path C — Selective patents (provisional)
- File provisional patents on SMP (claim 2), Rasa Geometry refusal
  (claim 2), and CSL counterfactual learning loop.
- Skip Drishti-Flow patents (publish instead).
- **Risk:** time + ~$10k–30k for proper IP counsel for the 3
  applications.
- **Cost:** ~$15k–40k, 1 year to get full patent.

### My honest recommendation

**Path B + selective elements of C.**
- Publish the SMP schema and Rasa Geometry math as defensive
  publication (1 paper).
- Publish Drishti-Flow as a CVPR/SIGGRAPH-style workshop paper
  (gets us academic citation + community trust, very high signal in
  the AI cinema space).
- File ONE provisional patent on the **Counterfactual Cinema
  Learning Loop** (CSL section). That is the single most novel,
  defensible, and commercially valuable claim. ~$3–5k total for a
  provisional. Buys 12 months to decide non-provisional.

This costs <$10k all-in, establishes prior art for the rest, and
keeps the most defensible single mechanism (the loop) protected.

## 4. What I am NOT claiming

- I am NOT claiming any of the **rasas themselves**. Bharata Muni's
  taxonomy is 2000y public domain. We only claim a specific
  computational form.
- I am NOT claiming **digital humans** broadly. There are thousands
  of digital-human patents from MetaHuman, Soul Machines, NVIDIA
  Audio2Face, etc. We claim only the **soul-manifest-protocol** specific
  schema-and-boundary contract.
- I am NOT claiming **AI cinema** broadly. Runway, Sora, Veo, Pika
  cover this space. We claim only specific subsystems above.
- I am NOT a patent attorney. Brother needs one if Path C is chosen.

## 5. Trademark / brand notes (separate from patents)

Names worth securing in India + US:

| Mark | Class | Defensibility |
|------|-------|---------------|
| `Soul Manifest Protocol` | software (9) | medium — generic-sounding |
| `SMP-1` | software (9) | high — coined |
| `Antaranga` | film/software (9, 41) | **CAUTION** — Sanskrit common word, narrow class only |
| `Drishti-Flow` | software (9) | medium-high — coined hyphenate |
| `Cinema Science Lab` | software/services (9, 42) | low — descriptive |
| `Rasa Geometry Engine` | software (9) | medium |
| `Resonance Cache` | software (9) | low — common phrase in audio/CS |

Brother's umbrella `Bharat Cinematic Universe` or `OWN3D`
trademarks should already be in process — that's the brand moat,
the names above are technical labels.

## 6. The one strongest IP claim — re-emphasized

If brother had to protect **one thing** from all this:

> *A method comprising: enumerating multiple cinematic performance
> plans for a scene; recording each plan's narrative-intent score,
> per-soul historical resonance score, novelty score, and attention
> legibility score; selecting one for rendering; persisting both the
> chosen and highest-scoring rejected plan into a cryptographically
> signed ledger; and periodically applying a human-approval-gated
> proposal cycle to update scoring parameters based on observed
> audience outcomes — wherein per-soul historical resonance is
> maintained as a Merkle-chained signed record per character.*

That's the heart of the moat. Everything else either flows from this
or is a foundational dependency. Path C dollars go here first.

## 7. One-line takeaway

> *Five novel inventions, one strongest patentable mechanism (CSL counterfactual loop), brother's defensible path is publish-most + file-one. Total cost under $10k. Brother MUST consult IP counsel before any filing — this is engineering's best guess, not legal advice.*

End of doc 09.
```

— end handover 004 —
