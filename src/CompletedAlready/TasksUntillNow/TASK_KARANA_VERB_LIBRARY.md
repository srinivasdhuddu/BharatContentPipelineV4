# TASK_KARANA_VERB_LIBRARY (KVL — BE-6)

> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) + [`13_INTERACTIVE_WORLDS_AND_CHARACTERS.md` §4](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md).

## Why this exists

`CharacterKit.PermittedVerbs` is an `IReadOnlyList<ActingVerbId>` in AIM 13 §4. Today the list is empty. KVL fills it with ~108 Indic-cinema acting verbs grounded in:

- **Natyashastra karanas** (108 codified body postures + transitions).
- **Bharatanatyam mudras** (hand gestures with grammar).
- **Navarasa** (9 emotional states with body-language signatures).
- **Modern cinema verbs** (idle, walk, run, sit-grace, embrace, refuse).

Each verb is a **deterministic blendshape + skeleton-keyframe template**, parameterized by `(intensity, duration, character_proportions_hash)`. Same inputs → byte-identical pose track.

## Scope

1. `KaranaVerbId` enum — 108 verbs minimum, brother-locked list authored alongside this task.
2. `KaranaVerbTemplate` sealed record — `(VerbId, IntensityRange, DurationRange, BlendshapeKeyframes, SkeletonKeyframes, CulturalLane, SigBlake2B256)`.
3. `KaranaVerbLibrary` — signed manifest of all 108 templates. Loaded at startup; refusal on tamper.
4. `KaranaVerbBaker` pure-static — `Bake(verbId, intensity, duration, characterProportionsHash) → PoseTrack`. Deterministic.
5. **PCDU integration:** `CharacterKit.PermittedVerbs` is a subset of `KaranaVerbId`. The subset is per-character (e.g., a child character may not have `vira-stance`; only `cancala`).
6. **Nativity overlay:** each verb has up to one `CulturalLane`-specific variant signed under the same root verb-id. E.g., `pranama` has T7-Tamil and T7-Hindi variants with slightly different shoulder rotation; both share the root.

## Definition of Done

- 108-verb manifest authored + signed + committed under `src/MyBrotherMemory/kvl-v0/`.
- `KaranaVerbBaker` deterministic across 1000 reruns.
- 5-verb fixture test: bake all 5 verbs on the Arjuna character kit → byte-identical pose tracks.
- `Ns = "VL.character.karana";` echoed in every `Reason`.
- Library tamper test: flip one byte in manifest → load refuses with signed audit.

## Falsifying gates

- **G-KVL1:** Bake determinism (1000 reruns → identical).
- **G-KVL2:** Tampered template → load refusal signed.
- **G-KVL3:** Cross-nativity variant test: bake `pranama` in T7-Tamil vs T7-Hindi → two distinct pose tracks, both verifying under the root verb signature.
- **G-KVL4:** PermittedVerbs respected: bake a non-permitted verb for a character → signed refusal.

## Dependencies

- [TASK_CHARACTERKIT_ASSEMBLY.md](./TASK_CHARACTERKIT_ASSEMBLY.md) (PermittedVerbs field)
- [TASK_STREAM_03_PERFORMANCE.md](./TASK_STREAM_03_PERFORMANCE.md) (consumer)

## Phase

D. Trigger phrase: `brother proceed karana library`.

## Honesty marker

Authoring 108 verbs is craft work. Until the manifest is signed and reviewed, the library is a stub. Status: **not started**. First 9 verbs (one per rasa) ship in Film#1; remaining 99 are post-Film#1 work.
