# 15 — Smart Rent vs Own Matrix

> Your quote: *"with free hand no compromise answers needs if we requires rented we can go in smarter ways as you said but can't wasted our time and money."*

Renting must be **surgical**, **design-time-only when possible**, and **kill-switchable** (OWN3D Law 18 pattern).

---

## The decision rubric

A capability is **RENTED** only if **all four** are true:
1. Building it ourselves would take > 6 weeks of focused work AND offers no scientific innovation lever.
2. Renting can be **design-time-only** (output is signed artefact ingested by our deterministic kernel — no runtime dependency).
3. Renting has a hard kill-switch (per-session toggle defaulting OFF).
4. Renting has a clear cost ceiling per session (Cost Guardian).

Otherwise → **OWNED**.

---

## The matrix

| Capability | Rent / Own | Rationale | Kill-switch |
|------------|-----------|-----------|-------------|
| **Emotional Topology kernel** | OWN | Core invention, deterministic ODE. | n/a |
| **Attention Physics kernel** | OWN | Core invention, novel `E(t)` multiplier. | n/a |
| **SVL dictionary curation (design-time)** | RENT (LLM Azure GPT-4/5) | Brainstorm token candidates, write meaning_vector drafts. Output reviewed + schema-validated + signed by brother before promotion. NEVER runs at runtime. | `ALLOW_EXTERNAL_LLM_DESIGN=false` default. |
| **SVL selector (runtime)** | OWN | Deterministic greedy with cliché_tax. | n/a |
| **Soul Rhythm kernel** | OWN | The deepest novelty. Stays owned. | n/a |
| **Directorial Intelligence kernel** | OWN | Conductor + continuity + sign. Stays owned. | n/a |
| **Cinematic Discovery LLM ideation (design-time)** | RENT (Azure GPT, optional) | Token mutation prose proposals during research session. | `ALLOW_EXTERNAL_LLM_DESIGN=false`. |
| **Cinematic Discovery VLM critic (design-time)** | RENT (Azure GPT-4V) | Score render proxy frames on "cinematic quality" + "novelty" during research session. | `ALLOW_EXTERNAL_VLM_DESIGN=false`. |
| **Cinematic Discovery scoring (runtime)** | OWN | EngagementKernel composite. | n/a |
| **Renderer (Blender 5.1 EEVEE-Next)** | OWN (open-source local) | Determinism + GPU efficiency. | n/a |
| **3D asset generation (Hunyuan3D + UniRig)** | OWN (delivered by OWN3DAssetCreatorAI sibling). | Sibling repo, local GPU. | n/a |
| **TTS voices (multilingual)** | RENT (Azure Speech / Sarvam) **or** OWN (Coqui local) | Hybrid. Default to local Coqui per nativity lane; fall back to Azure for lanes we don't yet own a voice for. Output cached deterministically. | `ALLOW_EXTERNAL_TTS=true` (bounded budget). |
| **Speech-to-text** | RENT (Whisper local) | Whisper is local-runnable. Default local. | n/a |
| **Music / BGM** | RENT initially (royalty-free libraries with cached, signed clip ids) | Music generation is hard; stub with library for now. | n/a |
| **Lipsync (visemes)** | OWN | 12-viseme deterministic mapping from phonemes; baked into rig. | n/a |
| **Engagement A/B telemetry** | OWN | Synthetic, deterministic. | n/a |
| **Provenance (RecipeSigner)** | OWN | Already shipped. | n/a |

---

## The "design-time rented" pattern

Rented LLM/VLM calls are wrapped in this pattern (per OWN3D Law 18):

```csharp
public static class ExternalLlmGate
{
    public static bool IsEnabled(string sessionFlag, IConfig cfg)
        => cfg.GetBool(sessionFlag, defaultValue: false)
        && cfg.GetDouble("ExternalCostBudgetUSD", 0.0) > 0.0
        && Environment.GetEnvironmentVariable("BROTHER_APPROVED_SESSION") == "yes";

    public static TArtefact Call<TArtefact>(
        string sessionFlag,
        IConfig cfg,
        Func<TArtefact> rentedCall,
        Func<TArtefact> ownedFallback)
    {
        if (!IsEnabled(sessionFlag, cfg)) return ownedFallback();
        var cost = CostGuardian.Begin();
        try { return rentedCall(); }
        finally { CostGuardian.End(cost); }
    }
}
```

This is the **kill-switch + budget + brother-approval** triple.

---

## The honest answer to "smarter rented ways"

- Rent **language and ideation** (LLM proposes; we sign or reject).
- Rent **broad voice coverage** until our 17-lane voiceprint corpus is complete.
- Rent **library music** until our music kernel is invented (post-SIL phase).
- **Own everything that touches the cinema decision** — the ODE, the attention field, the rhythm grammar, the conductor, the dictionary, the rig, the renderer.

This is "no compromise." Rent the periphery, own the core.

---

## What we explicitly REFUSE to rent

- **Image / video generation models** (Sora, Veo, Runway, etc.). They are statistical interpolators. SIL is causal craft. Mixing causes the system to lose its scientific defensibility.
- **Story / plot LLMs at runtime.** Plot is brother's; SIL is the craft layer.
- **Closed-source 3D asset providers.** OWN3D path owns this forever.
- **Cloud-rendered runtime.** Determinism requires local control.
- **Anything that breaks the seed-replay contract.**

Continue to file 16.
