# 04 — EPICS (E34–E51)

The research docs explicitly defined E34–E50 as the core innovation
stack. E51 is added by the AI to capture the Reflective Cinema
Cognition layer the user emphasised in the Misunderstanding doc.

| Epic | Name | One-line | Status |
|------|------|----------|--------|
| **E34** | **ENS** | Emotional Nervous System — one tensor driving every layer | NOT STARTED |
| **E35** | **CMS** | Cinematic Muscle System — emotional biomechanics & physical acting intelligence | NOT STARTED |
| **E36** | **MEI** | Mythic Environment Intelligence — worlds emotionally react to narrative | NOT STARTED |
| **E37** | **DCA** | Dynamic Cinematic Attention — camera as emotional attention itself | NOT STARTED |
| **E38** | **ESP** | Emotional Sound Physics — BGM emerges from world emotional state | NOT STARTED |
| **E39** | **CMR** | Cinematic Memory Residue — worlds emotionally remember past events | NOT STARTED |
| **E40** | **PLE** | Performance Language Engine — 17 nativity-specific embodiment grammars | NOT STARTED |
| **E41** | **ERM** | Emotional Render Modes — rendering behaviour adapts emotionally | NOT STARTED |
| **E42** | **SML** | Symbolic Motion Language — movement itself becomes symbolic storytelling | NOT STARTED |
| **E43** | **NES** | Narrative Energy Simulation — story emerges from emotional pressure evolution | NOT STARTED |
| **E44** | **RPR** | Real Performance Runtime — true rigged acting + realtime lipsync runtime | PARTIAL (A2/A3 placeholder) |
| **E45** | **RVI** | Runtime VFX Intelligence — emotionally emergent VFX | NOT STARTED |
| **E46** | **ETS** | Emotional Time System — psychological time dilation | NOT STARTED |
| **E47** | **UPC** | **Unified Performance Compiler — the heart of Cinema OS** | NOT STARTED |
| **E48** | _(reserved)_ | (gap in research enumeration) | — |
| **E49** | **ERSE** | Cinematic Possibility Exploration — search emotionally superior cinematic structures | NOT STARTED |
| **E50** | **ACS + CPBR** | Audience Consciousness simulation + Cinematic Physics Beyond Realism (emotional physics bends gravity/light/acoustics) | NOT STARTED |
| **E51** | **CRC** | Cinematic Reflection Cognition — system observes its own output, critiques, regenerates before final | NOT STARTED |

## Why E47 (UPC) is the heart

UPC compiles:
```
(StoryNode, NativityLane, Embodiment, ENSTensor)
  → PerformancePlan IR
```

Then every render leg (A1 frames, A2 motion, A3 speech, A4 mux, A5
asset) consumes the `PerformancePlan` — never free-form input.

Before UPC, the system was modular and orchestration-heavy. After
UPC, the system becomes **one synchronised cinematic organism**.

> "Cinema OS no longer assembles scenes. It compiles emotional
> reality into embodied cinema."

## ENS (E34) is the substrate UPC reads from

ENS is a multi-dimensional emotional tensor, not a scalar tag.

```json
{
  "suppressed_grief": {
    "intensity": 0.8,
    "stability": 0.2,
    "social_visibility": 0.1,
    "memory_linkage": 0.9,
    "symbolic_pressure": 0.7
  }
}
```

This tensor flows into:
- camera (DCA)
- lighting (ERM)
- music (ESP)
- environment (MEI)
- acting (CMS)
- motion (SML)
- pacing (ETS)
- VFX (RVI)

ENS values carry a Blake2b lineage hash so every emotional drift is
auditable and signed in the provenance bundle (this is an
above-research contribution; see `10_ABOVE_DOCS.md`).

## Convergence sub-stack (E34 + E47 + E51)

These three together transform Cinema OS from "modular orchestration"
into a unified cinematic organism. Until all three exist, the system
is structurally just a render pipeline with cryptographic receipts —
not yet Cinema OS.

## Epic-vs-Phase mapping

Roadmap (`09_ROADMAP.md`) consumes these epics in order:

| Phase | Epics included |
|-------|----------------|
| B (Real-Substrate) | none — exercises A1–A5 on real binaries |
| B+ (Embodied data types) | E34 ENS (v0), E40 PLE (nativity enum), data types only |
| C (UPC v0) | E47 UPC (v0) + PerformancePlan IR |
| D (Motion grammar) | E42 SML, E37 DCA, E36 MEI (basic) |
| E (Reflection) | E51 CRC, E50 ACS (audience sim subset) |
| F (Mythogenesis) | E49 ERSE, E50 CPBR (full) |
