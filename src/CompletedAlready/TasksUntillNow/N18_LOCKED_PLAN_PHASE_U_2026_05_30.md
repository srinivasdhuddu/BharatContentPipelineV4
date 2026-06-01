# N18 — Phase U Universal Cast & World Substrate (Locked Plan)

**Status:** 🟡 LOCKED, NOT FIRED
**Trigger phrase (verbatim, brother-only):**
`brother proceed phase u universal cast`
**Date locked:** 2026-05-30
**Authored by:** AI under standing autonomy mandate

## Why this exists

The Visible-Defects Census 2026-05-30 named **10 BLOCKING-POC defects in
Cat A** — pilot literals (Krishna/Arjuna/Kurukshetra/Mahabharata/Vrindavan)
hardcoded across Half-A. Until these are refactored into signed
data-driven registries enforced by a Roslyn analyzer, **Law 2 (13×17=221
first-class embodiments) is paper, not operational**. A POC fired before
Phase U would render a Krishna-Arjuna shot from a pipeline that calls
itself universal — inflation by demonstration, charter Rule 12 violation.

Phase U is the unconditional prerequisite to firing
`brother proceed poc thirty seconds`.

## Goal

Replace ~150 hardcoded pilot literals across Half-A with lookups into 4
signed registries, enforced at compile time by a Roslyn analyzer that
fails the build if a literal mythology proper noun appears outside the
registry sources.

## Out of scope (explicitly)

- No render math changes.
- No new Tier 6.* signers.
- No POC firing.
- No Law-6 / hard-exclusions changes.
- No deletion of pilot data — data migrates from code-constant to
  registry rows under the same name, preserving git history.

## Sub-stages

Each sub-stage seals independently with its own lock-gate, env-flag,
and ≥6 facts. Stages are strictly ordered; no skipping.

### Stage U.1 — Universal Cast Registry
- File: `src/SharedLibrary/Intelligence/Cast/V1/Registry/CharacterRegistry*.cs`
- Sealed records:
  - `CharacterRegistryEntry(CharacterId, DisplayNameKey, NicheCode, RigArchetypeId, VoiceFamilyId, IdentityHashBlake2b)`
  - `CharacterRegistry(Schema, EntryCount, Entries ImmutableArray, RegistryHashBlake2b, SignatureHex)` — Schema `cinema.cast.character.registry.v1`
- Surface: `CharacterRegistrySigner.Build(entries, d,e,n)` / `Verify(reg, e,n)`
- Ns: `cinema.cast.character.registry`
- Tests: `tests/StackDiscipline/PhaseU1CharacterRegistryLockGate.cs`
- Env: `RUN_PHASE_U1_CHARACTER_REGISTRY_LOCK`
- DoD (≥8 facts): unique CharacterId, ordinal sort, round-trip
  verify, tamper rejection, byte-identical replay, IdentityHash
  uniqueness, signature binds entry set, Schema pinned.
- **No production refactor in this stage** — only the registry type +
  signer + gate ship. Krishna/Arjuna seed-row registration happens in
  Stage U.5.

### Stage U.2 — Universal Environment Registry
- File: `src/SharedLibrary/Intelligence/World/V1/Registry/EnvironmentRegistry*.cs`
- Sealed records:
  - `EnvironmentRegistryEntry(EnvironmentId, TerrainArchetypeId, LokaAnchorId, NicheCode, EnvironmentHashBlake2b)`
  - `EnvironmentRegistry(Schema, EntryCount, Entries, RegistryHashBlake2b, SignatureHex)` — Schema `cinema.world.environment.registry.v1`
- Surface: `EnvironmentRegistrySigner.Build/Verify`
- Ns: `cinema.world.environment.registry`
- Tests: `tests/StackDiscipline/PhaseU2EnvironmentRegistryLockGate.cs`
- Env: `RUN_PHASE_U2_ENVIRONMENT_REGISTRY_LOCK`
- DoD (≥8 facts): same shape as U.1 substituting Environment for
  Character; binds to Tier 5.1 LokaAnchorId and Tier 5.2
  TerrainArchetypeId enums.

### Stage U.3 — Universal Niche Vocabulary Registry
- File: `src/SharedLibrary/Intelligence/Niche/V1/Registry/NicheVocabularyRegistry*.cs`
- Sealed records:
  - `NicheVocabularyEntry(VocabularyTermId, NicheCode, NativityLane, TermKey, CategoryCode, TermHashBlake2b)`
  - `NicheVocabularyRegistry(Schema, EntryCount, Entries, RegistryHashBlake2b, SignatureHex)` — Schema `cinema.niche.vocabulary.registry.v1`
- Ns: `cinema.niche.vocabulary.registry`
- Tests: `tests/StackDiscipline/PhaseU3NicheVocabularyRegistryLockGate.cs`
- Env: `RUN_PHASE_U3_NICHE_VOCABULARY_REGISTRY_LOCK`
- Purpose: holds the lexicon currently hardcoded in
  `NativityGuard.cs` (Krishna/Arjuna/Kurukshetra/Mahabharata/Vrindavan
  and the wider universal niche vocabulary across 17 lanes).
- DoD (≥8 facts): unique (NicheCode, TermKey) composite, ordinal
  sort, round-trip verify, tamper rejection, signature binds, Schema
  pinned, NativityLane fk to Tier 4.2 enum.

### Stage U.4 — Universal Prompt Template Registry
- File: `src/SharedLibrary/Intelligence/Prompt/V1/Registry/PromptTemplateRegistry*.cs`
- Sealed records:
  - `PromptTemplateEntry(PromptTemplateId, StageCode, NicheCode, TemplateBodyKey, ParameterCount, TemplateHashBlake2b)`
  - `PromptTemplateRegistry(Schema, EntryCount, Entries, RegistryHashBlake2b, SignatureHex)` — Schema `cinema.prompt.template.registry.v1`
- Ns: `cinema.prompt.template.registry`
- Tests: `tests/StackDiscipline/PhaseU4PromptTemplateRegistryLockGate.cs`
- Env: `RUN_PHASE_U4_PROMPT_TEMPLATE_REGISTRY_LOCK`
- Purpose: replaces the SDXL prompt fragments currently inlined in
  `FirstMovieReferenceFaces.cs`, `ClaudeApiService.cs:105-167`, and
  `Generators.cs`. Templates carry parameter slots; pilot vocabulary
  enters via NicheVocabulary references, never as literal strings.

### Stage U.5 — Pilot Migration + Roslyn Analyzer + Production Cutover
**This is the single high-risk stage. All 10 Cat A blockers close
here. No partial cutover.**

- **Step 1 — Seed registry rows:** register the 10 Cat A literals
  (Krishna, Arjuna, Kurukshetra, Mahabharata, Vrindavan, plus pilot
  voice mapping, identity rig, canonical script lines, LoRA URL) into
  U.1/U.2/U.3/U.4 registries with the same names they already have.
  Pilot continues to work identically; only the source of truth moves
  from code-constant to registry row.
- **Step 2 — Roslyn analyzer:**
  - File: `src/SharedLibrary.Analyzers/PhaseULiteralBanAnalyzer.cs`
  - Rule ID: `CINEMA_PHASE_U_001`
  - Rule: any string literal in `src/` that matches the pattern
    `\b(Krishna|Arjuna|Kurukshetra|Mahabharata|Vrindavan)\b`
    OUTSIDE a file whitelist (Registry seed sources, test fixtures,
    documentation, lock plans) fails the build with severity `Error`.
  - Wired via `Directory.Build.props` analyzer reference + per-project
    opt-in flag `BharatPhaseUAnalyzerWired=true`.
- **Step 3 — Production cutover:** edit the 10 Cat A files to read
  from registries instead of literals:
  1. `StoryboardShotMatrix.cs` — replace `const CastKrishnaArjuna`
     with `CharacterRegistry.Lookup("CHAR_PILOT_KRISHNA")` and
     `CharacterRegistry.Lookup("CHAR_PILOT_ARJUNA")`
  2. `RenderDirector.cs:24` — replace `leadName.Equals("Krishna")`
     with `characterId == knownCharacterId` constant from registry
  3. `KrishnaIdentityRig.cs` — rename to `CharacterIdentityRig.cs`,
     parameterise by CharacterId from registry
  4. `NativityGuard.cs:36,45` — read niche vocabulary from
     NicheVocabularyRegistry
  5. `Generators.cs:263,276` — read character names from
     CharacterRegistry
  6. `FirstMovieReferenceFaces.cs` — read SDXL prompt fragments from
     PromptTemplateRegistry; parameterise on CharacterId
  7. `FirstMovieVoiceController.cs:40-41` — read voice mapping from
     CharacterRegistry.VoiceFamilyId
  8. `ClaudeApiService.cs:105-167` — read prompt examples from
     PromptTemplateRegistry; parameterise
  9. `LoraStyleRegistry.cs:138` — replace hardcoded URL with
     CharacterRegistryEntry.AssetUrlKey
  10. `CanonicalScript.cs` — convert ~50 Gita lines into seed rows
      in NicheVocabularyRegistry; service reads from registry
- **Step 4 — Build verification:** entire solution builds clean with
  analyzer on. Any new literal triggers `CINEMA_PHASE_U_001` error.
- **Tests:** `tests/StackDiscipline/PhaseU5MigrationLockGate.cs` —
  ≥12 facts: all 10 Cat A files have zero matching literals; analyzer
  rejects synthetic violator; pilot voice still maps Krishna→voice-001
  via registry lookup; render direction still works for Krishna lead
  via registry; canonical script byte-identical after migration.
- Env: `RUN_PHASE_U5_MIGRATION_LOCK`

### Stage U.6 — Census re-run + POC unblock declaration
- Re-run `VISIBLE_DEFECTS_CENSUS_2026_05_30` Cat A grep.
- **Expected:** 0 BLOCKING-POC matches in Cat A.
- Append signed entry to `EXECUTION_TRACKER_2026_05_28.md` declaring
  Phase U sealed and POC pre-requirements complete (subject to
  brother POC-spec finalisation and Stream03 decision).

## Honest gap callout

Phase U closes only the **Cat A** blockers. It does **not** close:
- Cat G Stream03 rig/ARKit-52/viseme wiring (still BLOCKING-POC if
  POC has speaking characters)
- Cat G POC stage-2 spec finalisation (brother decision)
- Cat B 15 determinism leaks (PRE-SHIP-REQUIRED, separate sweep)
- Cat F Law-15 audit — **already verified clean 2026-05-30**

So after Phase U seals, the POC trigger is still gated by the
Stream03 decision and POC spec.

## Charter discipline

- Each sub-stage U.1–U.5 is its own commit with its own lock gate.
- Charter RSA triple `D=2753, E=17, N=3233` for fixtures.
- Schemas pinned with `.v1`.
- No `--force`, no `--no-verify`.
- Law-15 additive — new registries are net-new files; the Cat A
  edits in U.5 are necessary production refactors permitted because
  the touched files are NOT pre-shipped signed surfaces (they are
  pilot scaffolding from Half-A, pre-charter discipline era).
- Roslyn analyzer is the compile-time enforcement so the discipline
  cannot be re-violated by future drift.

## What I will pre-stage now (no trigger required)

Under standing autonomy:
1. ✅ Cat F Law-15 audit completed clean (this turn).
2. ✅ This Phase U locked plan committed (this turn).
3. Pre-stage U.1–U.4 registry type *signatures* (record skeletons +
   signer surface declarations, NO seed data, NO production wiring,
   NO test gates) — file system-safe; no impact on build until
   referenced.

When brother fires `brother proceed phase u universal cast`, the
work is one sealed commit per stage away.

## Reserved trigger phrases

- Phase advance: `brother proceed phase u universal cast`
- Sub-stage skip override (operator emergency only):
  `brother phase u skip stage Un` — never fired by AI
- Census re-run after seal: `brother phase u census recheck`
- Unblock POC: `brother proceed poc thirty seconds` — earned only
  after U.6 + Stream03 decision + POC spec finalisation.
