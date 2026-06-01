# TASK — Phase U · Universal Cast & World Substrate (un-hardcode Half-A)

| Field | Value |
|---|---|
| Source audit | `2026-05-23 subagent gap report` — ~150 hardcoded Krishna/Arjuna/Kurukshetra hits across 20+ Half-A files |
| Where | `SharedLibrary/`, `AssetFactoryService/Services/`, `VoiceService/`, `ContentService/`, `IntelligenceService/`, `OrchestratorService/Services/FirstMovie/` (call-sites only — quarantine handled by [TASK_ARCH_QUARANTINE_FIRSTMOVIE.md](./TASK_ARCH_QUARANTINE_FIRSTMOVIE.md)) |
| Phase | **U** — runs BEFORE Phase M / Film#1 / Phase E / any new asset surface |
| % complete | **0 %** |
| Verdict | **NOT STARTED** — codebase ships a Krishna-Arjuna-Kurukshetra demo dressed as a 221-cell universal engine |

## Problem statement (Law-18, honest)

The AIM at [03_OUTPUT_MATRIX.md](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md) + [13_INTERACTIVE_WORLDS_AND_CHARACTERS.md](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) promises a **221-cell universal cinematic OS** (13 story-categories × 17 nativity-lanes, every cell first-class). The code today **violates** that promise:

- `SharedLibrary/Storyboard/StoryboardShotMatrix.cs:82` — `CastKrishnaArjuna = ImmutableArray.Create("arjuna","krishna","narrator")`
- `SharedLibrary/Ml/RenderDirector.cs:24` — `if (leadName.Equals("Krishna", ...))` (string-equality character branching)
- `SharedLibrary/Identity/KrishnaIdentityRig.cs` — whole file named after one character; `const string CharacterId = "krishna"`
- `AssetFactoryService/Services/NativityGuard.cs:36,45` — Indic vocab `{"ram","sita","krishna","arjuna","shiva","vishnu","ganesh","hanuman"}` hardcoded
- `AssetFactoryService/Services/Generators/Generators.cs:263,276` — `if (key.Contains("krishna") \|\| key.Contains("arjuna")) ... if (bag.Contains("kurukshetra")) return BlenderEnvironments.Battlefield`
- `AssetFactoryService/Services/FirstMovie/FirstMovieReferenceFaces.cs:36-52` — `["krishna"]` + `["arjuna"]` keys + Krishna-specific SDXL prompts
- `VoiceService/Controllers/FirstMovieVoiceController.cs:40-41` — `["krishna"]="abhilash"`, `["arjuna"]="hitesh"`
- `ContentService/Services/ClaudeApiService.cs:105,119,144` — Claude prompt examples hardcode Krishna
- `StyleService/LoraStyleRegistry.cs:138` — `"Shri_Krishna_as_Ambassador.jpg"` LoRA reference URL
- `SharedLibrary/FirstMovie/CanonicalScript.cs` — entire 50+ line script hardcoded to Krishna/Arjuna dialogue
- `SharedLibrary/Identity/KrishnaIdentityRig.cs:75-76` — reference face entries
- `SharedLibrary/Voice/IVoiceProvider.cs:23` — example voice IDs `"krishna-male-warm","arjuna-male-young"`
- `IntelligenceService/Data/Entities/CharacterIdentityEntity.cs:15` — example doc string `"krishna","fisherman"`

The `FirstMovie/` folder isolation is handled by [TASK_ARCH_QUARANTINE_FIRSTMOVIE.md](./TASK_ARCH_QUARANTINE_FIRSTMOVIE.md). **This task covers the residue in Half-A** — the files we keep that still leak Film#1 identity into the universal substrate.

## Inviolable rule (Charter Law 15)

NO file deleted. NO character name purged from disk. NO `Niche.BhagavadGita` removed (that is intentional first-class niche support — keep). Instead: **move hardcoded literals into signed config registries**, replace string equality with `IdentityHash` comparisons, parameterise prompt/voice/lora templates.

## Acceptance criteria

1. **`CharacterRegistry` (signed config record)** — `sealed record CharacterRegistryEntry(string CharacterId, string DisplayName, string IdentityHashBlake2b, string NativityLaneTag, IReadOnlyList<ReferenceFaceEntry> Faces, IReadOnlyList<VoiceBinding> Voices, IReadOnlyList<string> PromptTemplateIds)`. Stored under `src/SharedLibrary/Intelligence/Cast/V1/` with the same NES sign+verify pattern as `FilmIdentityReceipt`. **No character literal appears outside this registry.**
2. **`NicheVocabularyRegistry`** — replaces the hardcoded Indic vocab in `NativityGuard.cs`. Each entry `(NativityLaneTag, IReadOnlyList<string> AllowedVocab, IReadOnlyList<string> ForbiddenVocab)`, signed.
3. **`EnvironmentRegistry`** — replaces `Generators.cs:276` env-name string-matching with `EnvironmentKindTag` enum + signed lookup table.
4. **`PromptTemplateRegistry`** — Claude prompt examples + LoRA references parameterised by `CharacterId` lookup against registry (1).
5. **`RenderDirector.cs` refactor** — replace `leadName.Equals("Krishna", ...)` with `lead.IdentityHash == registry.LookupByCharacterId(id).IdentityHash`. String equality on character names is **forbidden** post-Phase-U.
6. **Rename `KrishnaIdentityRig.cs`** → `CharacterIdentityRig.cs` (or move into `Cast/V1/`); keep the Krishna-specific data as a registered entry of the new universal class. Charter Law 15: original filename retained as a forwarding-alias `KrishnaIdentityRig` partial that delegates to the new class for backwards compatibility — **no breaking deletes.**
7. **Gate:** Roslyn analyzer (or test-suite walk over compiled assemblies) **fails the build** if any string literal in Half-A matches a member of the forbidden set: `{"krishna","arjuna","ram","sita","kurukshetra","mahabharata","bhagavad"}` (case-insensitive) **outside** the registry classes + the quarantined `FirstMovie/` folder + the `Niche.BhagavadGita` enum value + intentional doc-comment examples explicitly tagged `<!-- AllowHardcode -->`.
8. **Determinism:** same `CharacterRegistry` + same input → byte-identical render output.
9. **Lock gate `PhaseULockGate`** — env `RUN_PHASE_U_LOCK=1`, ≥ 12 falsifying tests:
   - Registry sign/verify roundtrip + tamper-refusal on every signed axis
   - Forbidden-literal walk finds zero hits in Half-A (excluding the registry + quarantine + tagged comments)
   - `RenderDirector` accepts a non-Krishna character via IdentityHash and routes correctly
   - At least 2 registered characters from 2 different nativity lanes prove orthogonality
   - `NicheVocabularyRegistry` rejects vocab not in its allow-list with namespaced reason
   - `EnvironmentRegistry` lookup returns deterministic env-kind for known input + namespaced refusal for unknown
   - `KrishnaIdentityRig` partial-alias proves backwards-compat (Law-15 witness)

## Gate

- Charter test suite green (zero regression).
- `PhaseULockGate` 12+/0/0 green.
- Forbidden-literal walk: **0 hits** in Half-A outside whitelist.
- Existing FirstMovie path still works (regressions blocked by Charter test).

## Brother's standing critique that birthed this task

> *"refactor that hardcoded things from the code base its not at all supposed principle even for lab practice in the industry"* (2026-05-23 night)

## Phase ordering

Phase U **precedes** Phase M / Film#1 / Phase E / Roadmap C. Without Phase U, every "universal" claim made by `FilmIdentityReceipt` and downstream Phase M receipts is a fiction.
