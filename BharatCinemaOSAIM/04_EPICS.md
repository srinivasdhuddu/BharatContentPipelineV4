# 04 — The Epics (E34 – E51)

← Back to [AIM.md](./AIM.md)

Cinema OS is organised around 18 amendment epics on top of the original 50-epic master plan. E47 (UPC) is the heart; every other epic feeds or consumes UPC.

## 1. Epic catalogue

| Epic | Name | One-line | Status |
|---|---|---|---|
| **E34** | **ENS** — Emotional Nervous System | one tensor driving every layer | ✅ shipped (v0, 8-axis tensor, signed lineage) |
| **E35** | **CMS** — Cinematic Muscle System | emotional biomechanics + physical acting | ⚠️ scaffolded |
| **E36** | **MEI** — Mythic Environment Intelligence | worlds emotionally react | ⚠️ scaffolded |
| **E37** | **DCA** — Dynamic Cinematic Attention | camera as emotional attention itself | ⚠️ scaffolded |
| **E38** | **ESP** — Emotional Sound Physics | BGM emerges from world state | ⚠️ scaffolded |
| **E39** | **CMR** — Cinematic Memory Residue | worlds remember past events | ⚠️ scaffolded |
| **E40** | **PLE** — Performance Language Engine | 17 nativity-specific grammars | ✅ enum-scaffolded |
| **E41** | **ERM** — Emotional Render Modes | rendering adapts emotionally | ⚠️ scaffolded |
| **E42** | **SML** — Symbolic Motion Language | movement becomes storytelling | ⚠️ scaffolded |
| **E43** | **NES** — Narrative Energy Simulation | story emerges from pressure | ⚠️ scaffolded |
| **E44** | **RPR** — Real Performance Runtime | true rigged acting + lipsync | ⚠️ A2/A3 placeholder only |
| **E45** | **RVI** — Runtime VFX Intelligence | emotionally emergent VFX | ⚠️ scaffolded |
| **E46** | **ETS** — Emotional Time System | psychological time dilation | ⚠️ scaffolded |
| **E47** | **UPC** — Unified Performance Compiler | **THE HEART** | ✅ `Assemble(...)` shipped |
| E48 | (reserved) | — | — |
| **E49** | **ERSE** — Cinematic Possibility Exploration | search superior cinematic structures | ⚠️ scaffolded |
| **E50** | **ACS + CPBR** — Audience Consciousness + Cinematic Physics Beyond Realism | audience-aware emotional physics | ⚠️ scaffolded |
| **E51** | **CRC** — Cinematic Reflection Cognition | system critiques its own output | ⚠️ scaffolded |

Plus the matrix epic:

| Epic | Name | One-line | Status |
|---|---|---|---|
| **E10** | **Matrix221** | 13 × 17 = 221 framework | ✅ shipped (Cell + Bundle + Receipt + Aggregate + Runner) |

## 2. Why E47 (UPC) is the heart

```
(StoryNode, NativityLane, Embodiment, ENSTensor)
        │
        ▼
   UPC.Assemble(...)
        │
        ▼
   PerformancePlan IR  ◄── the only render contract (Law 4)
        │
        ├─► Performance Runtime (A2 acting + lipsync)
        ├─► Environment Runtime (A4 env GN + particles)
        ├─► Cinematic Runtime (A1 camera + framing)
        ├─► Acoustic Runtime (A6 adaptive BGM)
        ├─► World Runtime (A7 persistence + memory residue)
        ├─► Narrative Runtime (A8 emergence)
        ├─► Reflective Runtime (A9 critique)
        └─► Asset Runtime (A10 manifest)
```

**Before UPC:** modular services, orchestration-heavy, each runtime negotiates with the others.
**After UPC:** one synchronised cinematic organism. Every runtime reads the same plan; nothing negotiates; nothing drifts.

The shipped signature (in `SharedLibrary`):

```csharp
PerformancePlan Assemble(
    StoryNodeId storyNodeId,
    NativityLane nativityLane,
    EmbodimentId embodimentId,
    EnsEmotionalTensor tensor,
    RigCurves rigCurves,
    CameraPath cameraPath,
    EnvironmentSpec environment,
    BgmStems bgmStems,
    VfxCues vfxCues,
    LipsyncCurves lipsyncCurves
)
```

## 3. Counterfactual cinema (E47 contract)

Every `PerformancePlan` emitted by UPC carries **one signed counterfactual branch** — "what if emotion were X instead". This is not optional; it is a contract field. It means every cinematic decision the system makes has an auditable road-not-taken.

See [10_INNOVATIONS_BEYOND_RESEARCH.md](./10_INNOVATIONS_BEYOND_RESEARCH.md) innovation #6.

## 4. The runtimes consuming UPC

The eight runtimes that read `PerformancePlan` are defined in [05_RUNTIMES.md](./05_RUNTIMES.md). All eight are equal peers; none has a privileged relationship with the compiler. The compiler is the contract author; the runtimes are contract consumers.

## 5. What "scaffolded" means honestly

For E35, E36, E37, E38, E39, E41, E42, E43, E44, E45, E46, E49, E50, E51 — the codebase contains 2–3 files each holding:

- A namespace declaration.
- A primary record / interface declaration.
- An `Assemble(...)` or `Derive(...)` signature.

These are **contracts**, not **implementations**. The cinematic engine itself — the math that turns ENS into wind speed, attention into camera framing, character pressure into pose deltas — is the work of phases C through F. See [09_ROADMAP.md](./09_ROADMAP.md) and [11_REMAINING_WORK.md](./11_REMAINING_WORK.md).

This is stated honestly because Law 18 (Truthful Verdicts) requires it.
