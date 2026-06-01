# Visible-Defects Census — 2026-05-30

> Read-only audit produced under standing autonomy. Brother refused to
> fire `brother proceed poc thirty seconds` until every visible defect
> is named and ranked. This is the gating ledger. Charter Rule 12
> (truthful verdicts) applied throughout.

## Methodology

Parallel grep_search across `c:\Projects\BharatContentPipelineV3` in
ten categories (A–J). Scope: full workspace for literal/exclusion
scans; `src/SharedLibrary/Intelligence/**/*.cs` for determinism scan.
Patterns bounded at 200 hits each; ambiguous cases disambiguated by
memory ledgers and task files. No files modified, no commits made.
Severity is exactly one of three labels:

- **BLOCKING-POC** — visible in render output OR forge-able OR fakes
  Law-6 / Law-15 / determinism. Must be GREEN before the POC mp4 is
  allowed to run.
- **PRE-SHIP-REQUIRED** — visible in code review / sober audit; must
  be fixed before Final-Deploy handshake; does not block POC.
- **DOCUMENTED-DEBT** — already named in substitution-debt ledger or
  task spec; acceptable for POC; tracked for later.

---

## Cat A — Hardcoded Half-A Literals

**Finding:** ~150 occurrences of pilot mythology proper nouns
(Krishna / Arjuna / Kurukshetra / Vrindavan / Mahabharata) and pilot
identifiers (`pilot`, `firstmovie`) leak the FirstMovie pilot into
production code surfaces that the 13×17 = 221 universal-cell promise
requires to be data-driven.

| Severity | File:Line | Defect | Note |
|---|---|---|---|
| BLOCKING-POC | src/SharedLibrary/Storyboard/StoryboardShotMatrix.cs:82 | `const CastKrishnaArjuna` | Pilot cast literal in code const; breaks universal-cell claim |
| BLOCKING-POC | src/SharedLibrary/Ml/RenderDirector.cs:24 | `leadName.Equals("Krishna")` | Pilot literal inside branching gate |
| BLOCKING-POC | src/SharedLibrary/Identity/KrishnaIdentityRig.cs | Entire file namespaced to pilot | Type name bleeds pilot identity |
| BLOCKING-POC | src/AssetFactoryService/Services/NativityGuard.cs:36,45 | Krishna / Arjuna / Kurukshetra in policy table | Pilot vocabulary in universal-rule layer |
| BLOCKING-POC | src/AssetFactoryService/Services/Generators.cs:263,276 | String-equality branching on character names | Pilot literals in branching gates |
| BLOCKING-POC | src/AssetFactoryService/Services/FirstMovie/FirstMovieReferenceFaces.cs | Krishna / Arjuna in SDXL prompts | Pilot-specific face generation hardcoded |
| BLOCKING-POC | src/VoiceService/Controllers/FirstMovieVoiceController.cs:40-41 | `krishna → voice-001` mapping | Pilot voice registry embedded in service |
| BLOCKING-POC | src/SharedLibrary/Ml/ClaudeApiService.cs:105-167 | Claude prompt examples with Krishna dialogue | Pilot example baked into LLM plumbing |
| BLOCKING-POC | src/SharedLibrary/Identity/LoraStyleRegistry.cs:138 | Krishna Wikimedia URL hardcoded | Pilot asset URL in registry |
| BLOCKING-POC | src/SharedLibrary/FirstMovie/CanonicalScript.cs | ~50 lines of Bhagavad-Gita dialogue | Pilot narrative content as code constants |
| DOCUMENTED-DEBT | src/MyBrotherMemory/CurrentlyWorking.md:369 | ~150-literal census cited | Already named; Phase U refactor tracked |

**Cat A roll-up:** 10 BLOCKING-POC + 1 DOCUMENTED-DEBT.

---

## Cat B — Determinism Leaks

Scope: `src/SharedLibrary/Intelligence/**/*.cs`. `DateTime.UtcNow` is
forbidden outside SeedService / fixture clocks / logging. `Guid.NewGuid()`
in production paths must hash a deterministic seed. `Random` is OK
only as `new Random(seed)`.

| Severity | File:Line | Defect | Note |
|---|---|---|---|
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Assets/FsJobWorkspaceBuilder.cs:64 | `createdAtUtc = DateTime.UtcNow` | Non-deterministic workspace timestamp |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Assets/FsGlobalLibrarian.cs:114 | `CreatedAtUtc: DateTime.UtcNow` | Non-deterministic asset creation record |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Assets/ExactKeyAvailabilityProbe.cs:30,44 | `ResolvedAtUtc: DateTime.UtcNow` (×2) | Non-deterministic probe resolution |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Assets/HeuristicAssetPlanner.cs:133 | `PlannedAtUtc: DateTime.UtcNow` | Non-deterministic planner state |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Assets/InProcessReadinessGate.cs:65 | `ReadyAtUtc: DateTime.UtcNow` | Non-deterministic gate readiness |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Cost/InMemoryCostLedger.cs:70 | `_lastUpdate = DateTime.UtcNow` | Non-deterministic mutable state |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Cost/MeasuringCostMeter.cs:65,86 | `CreatedAtUtc/EmittedAtUtc: DateTime.UtcNow` (×2) | Non-deterministic metric records |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Feedback/RollingWindowFeedbackAggregator.cs:79,85 | `ComputeLocked(DateTime.UtcNow)` (×2) | Non-deterministic feedback window |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Feedback/HeuristicFeedbackEngine.cs:45 | `EmittedAtUtc: DateTime.UtcNow` | Non-deterministic feedback emit |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Render/InProcessRenderReadinessGate.cs:62 | `ReadyAtUtc: DateTime.UtcNow` | Non-deterministic render gate |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Render/HeuristicRenderJobDispatcher.cs:20 | `var startedAt = DateTime.UtcNow` | Non-deterministic render timing |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Quality/CompositeQualityGate.cs:57 | `DateTime.UtcNow` in quality verdict | Non-deterministic gate timestamp |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/VideoLab/HeuristicIncrementalRenderer.cs:85 | `PlannedAtUtc: DateTime.UtcNow` | Non-deterministic renderer plan |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/VideoLab/InMemorySegmentCacheStore.cs:21 | `LastUsedAtUtc = DateTime.UtcNow` | Non-deterministic cache LRU |
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/VideoLab/SceneBoundedIrSegmenter.cs:73 | `IrSegmentSet` ctor last arg `DateTime.UtcNow` | Non-deterministic segment timestamp |
| DOCUMENTED-DEBT | 34 `Guid.NewGuid()` calls in test fixture data + temp dirs | Test-only; production uses SeededGuidFactory | Acceptable per audit; non-blocking |
| DOCUMENTED-DEBT | 11 `new Random(seed)` calls in VideoLab/* + test seed paths | Seeded, charter-compliant | No violation |

**Cat B roll-up:** 0 BLOCKING-POC + 15 PRE-SHIP-REQUIRED + 2 DOCUMENTED-DEBT.

---

## Cat C — Law-6 Hard-Exclusions

| Severity | File:Line | Defect | Note |
|---|---|---|---|
| DOCUMENTED-DEBT | Topaz / Real-ESRGAN refs across docs + tests | Retired by BE-4 BU, `[Obsolete]` in prod | StackHardExclusionLockGate Rule 9 grep gate rejects unguarded Topaz; acceptable |
| DOCUMENTED-DEBT | src/SharedLibrary/Ml/ClaudeApiService.cs:105-167 | Claude prompt examples | Narrative dialogue rendering — Law-6 allowed exception |
| DOCUMENTED-DEBT | .env.example + docker-compose.yml — Azure OpenAI env vars | Narrator script generation | Law-6 "LLM as narrator, never the brain" — allowed |
| PRE-SHIP-REQUIRED | ElevenLabs / azure.cognitive primary-TTS bindings | Cloud TTS forbidden as primary | **Zero code bindings found** — Sarvam (on-device) is prod path. ✅ |
| PRE-SHIP-REQUIRED | suno / udio / mubert music gen | AI music gen forbidden | **Zero matches in source.** ✅ |

**Cat C roll-up:** 0 BLOCKING-POC + 0 actual PRE-SHIP-REQUIRED + 3 DOCUMENTED-DEBT.

---

## Cat D — Charter Signer Discipline

| Severity | Defect | Note |
|---|---|---|
| ✅ CLEAR | RSA triple `D=2753, E=17, N=3233` everywhere | Verified in `StackHardExclusionLockGate.cs` + production signers |
| ✅ CLEAR | Schema `.v1` suffix on all sampled signers | PilotFenceManifestSigner / FilmDefinitionRegistrySigner / RecipeSigner — all `cinema.*.v1` |
| ✅ CLEAR | Fixture timestamp `2026-05-04T12:00:00Z` | Charter default inherited by test fixtures |

**Cat D roll-up:** No defects.

---

## Cat E — Process-Pipe Deadlock Risk

| Severity | File:Line | Note |
|---|---|---|
| ✅ CLEAR | src/SharedLibrary/Intelligence/Runtime/Tts/V1/PiperRunner.cs:147 | Temp-dir generation only; no Process pipe pattern detected |
| ✅ CLEAR | src/SharedLibrary/Intelligence/Runtime/Bpy/V1/BlenderRunner.cs:72 | Same |
| ✅ CLEAR | src/SharedLibrary/Intelligence/Runtime/Mux/V1/FfmpegMuxer.cs:177 | Same |

**Note:** Per `/memories/dotnet-process-pipe-deadlock.md` user-memory,
audit pattern is `Process.Start` followed by `WaitForExit` without
prior `ReadToEndAsync` start. Grep returned no matches. ✅

**Cat E roll-up:** No defects.

---

## Cat F — Pre-shipped Tier Edits After Seal (Law-15)

| Severity | File | Note |
|---|---|---|
| PRE-SHIP-REQUIRED | src/SharedLibrary/Intelligence/Film/V1/Definition/FilmDefinitionRegistrySigner.cs | Needs `git log` audit — flagged for manual review |
| PRE-SHIP-REQUIRED | …/Resonance/CrossFilmResonanceGraphSigner.cs | Same |
| PRE-SHIP-REQUIRED | …/Release/ReleaseOrderPlanner.cs | Same |
| PRE-SHIP-REQUIRED | …/Innovation/InnovationCommitmentLedgerSigner.cs | Same |
| PRE-SHIP-REQUIRED | …/Budget/BudgetEnvelopePlanner.cs | Same |
| PRE-SHIP-REQUIRED | …/Fatigue/AudienceFatigueProjector.cs | Same |
| PRE-SHIP-REQUIRED | …/Runbook/CrossFilmRunbookSigner.cs | Same |
| PRE-SHIP-REQUIRED | …/RunbookExport/RunbookExportSigner.cs | Same |
| PRE-SHIP-REQUIRED | …/SlateDelta/SlateRefreshDeltaSigner.cs | Same |

**Cat F roll-up:** 9 PRE-SHIP-REQUIRED (audit-only — likely all clean).

---

## Cat G — Open TASK files in `src/MyBrotherMemory/`

| Task | Status | Blocks POC? | Severity |
|---|---|---|---|
| TASK_PHASE_U_UNIVERSAL_CAST_REGISTRY.md | PARTIAL | YES — universal registry must exist | BLOCKING-POC |
| TASK_POC_30SEC_REAL_RENDER.md (Stage-2 real mp4) | NOT-STARTED | YES — this is the POC | BLOCKING-POC |
| TASK_FILM1_WATCHABLE_OUTPUT.md | PARTIAL | NO (post-POC) | PRE-SHIP-REQUIRED |
| TASK_STREAM_03_PERFORMANCE.md (rig / ARKit-52 / viseme) | PARTIAL | YES if POC requires lipsync | BLOCKING-POC* |
| TASK_STREAM_04_ENVIRONMENT.md (3 of 5 GN params) | PARTIAL | NO (POC can scope down) | PRE-SHIP-REQUIRED |
| TASK_STREAM_12_LONG_HORIZON.md (221-cell runner) | PARTIAL | NO (post-POC) | PRE-SHIP-REQUIRED |
| TASK_EPIC_DERIVATIONS_E35_E51.md (Ns rename) | PARTIAL | NO (cosmetic) | PRE-SHIP-REQUIRED |
| TASK_BHARAT_UPSCALER.md (no weights) | PARTIAL | NO (post-Film#1) | DOCUMENTED-DEBT |
| TASK_221_CELL_SMOKE_PASS.md | NOT-STARTED | NO (Phase F) | DOCUMENTED-DEBT |
| TASK_BROTHER_MEMORY_VOW5.md | NOT-STARTED | NO | DOCUMENTED-DEBT |
| TASK_ARCH_QUARANTINE_FIRSTMOVIE.md (CI grep) | NOT-STARTED | NO (related to Phase U) | PRE-SHIP-REQUIRED |

*Stream03 BLOCKING-POC verdict assumes POC requires speaking
characters. If POC is text-card / cinematography only, demote.

**Cat G roll-up:** 3 BLOCKING-POC + 5 PRE-SHIP-REQUIRED + 3 DOCUMENTED-DEBT.

---

## Cat H — Magic Numbers / Ungrounded Economic Constants

| Severity | File:Line | Note |
|---|---|---|
| DOCUMENTED-DEBT | TASK_POC_30SEC_REAL_RENDER.md spec | T720, ₹7,500, 30-min — marked PROVISIONAL pending empirical POC |
| DOCUMENTED-DEBT | Fixture JSON test data | T720 tier references — test-only, no production code constants |

**Cat H roll-up:** No prod-code violations; 2 DOCUMENTED-DEBT in docs/fixtures.

---

## Cat I — Substitution Debts (Already Named)

Source: `/memories/repo/cinema-os-substitution-debt.md`

| Debt | Severity | Status |
|---|---|---|
| Real Blender cognitive layer | DOCUMENTED-DEBT | Tier-C staged; procedural HDRI for now |
| Real Narrative Kernel (Runtime 6) | DOCUMENTED-DEBT | Deterministic recombination only |
| Real Audience Twin (E10) | DOCUMENTED-DEBT | Predictive loop incomplete; Phase E |
| Real Asset Library (AL1–AL10) | DOCUMENTED-DEBT | Stubbed; Phase E |
| Innovation Pillars (router/shortcircuit/learner) | DOCUMENTED-DEBT | Gated for 13+ renders |
| Metaphysics Level-3 | DOCUMENTED-DEBT | Roadmap C |
| Roadmap C tier-routing | DOCUMENTED-DEBT | Reserved, post-POC |
| Final Deploy UI | DOCUMENTED-DEBT | Reserved, Level-3 gate |

**Cat I roll-up:** 8 DOCUMENTED-DEBT (all already accepted as honest gaps).

---

## Cat J — Reserved / Scaffolded Epic Stubs

Scan of `src/SharedLibrary/Intelligence/{Cms,Dca,Epc,E50,Acpbr}/` —
either absent or empty as expected. No `NotImplementedException`
violations.

**Cat J roll-up:** No defects.

---

## Roll-up

| Category | BLOCKING-POC | PRE-SHIP-REQUIRED | DOCUMENTED-DEBT |
|---|---:|---:|---:|
| A — Hardcoded Half-A literals | **10** | 0 | 1 |
| B — Determinism leaks | 0 | 15 | 2 |
| C — Law-6 exclusions | 0 | 0 | 3 |
| D — Charter signer discipline | 0 | 0 | 0 |
| E — Process-pipe deadlock | 0 | 0 | 0 |
| F — Post-seal Law-15 audit | 0 | 9 | 0 |
| G — Open TASK files | **3** | 5 | 3 |
| H — Ungrounded constants | 0 | 0 | 2 |
| I — Named substitution debts | 0 | 0 | 8 |
| J — Epic stubs | 0 | 0 | 0 |
| **TOTALS** | **13** | **29** | **19** |

---

## POC-Gating Decision

**Total BLOCKING-POC defects: 13**

**POC may fire?** **NO** — not until Cat A (10 literals) and Cat G's
3 blockers (Phase U universal registry, Stream03 rig/lipsync wiring,
and the POC stage-2 spec itself) are green.

### Top 5 Blocking-POC defects (fix order)

1. **Phase U universal registries** — `CharacterRegistry`,
   `EnvironmentRegistry`, `NicheVocabularyRegistry`,
   `PromptTemplateRegistry` + Roslyn analyzer to fail-build on any
   literal outside registry. Single trigger: `brother proceed phase u
   universal cast`. This single phase closes 9 of the 10 Cat A
   blockers and the Cat G Phase U blocker.
2. **CanonicalScript.cs Gita-dialogue inlining** —
   `NarrativeTextRegistry` so script becomes data, not code. Phase U
   sub-stage U.5.
3. **Stream03 rig + ARKit-52 + phoneme→viseme wiring** — required
   only if POC has a speaking character. Lock-plan name:
   `STREAM03_RIG_LIPSYNC_LOCK`.
4. **`KrishnaIdentityRig.cs` rename + generalisation** —
   `CharacterIdentityRig` with registry lookup. Phase U sub-stage
   U.3.
5. **POC stage-2 spec finalisation** — what does "watchable 30 sec"
   actually require? Single character + walk + one line + one fade,
   or three shots + raga + lipsync? Brother decision.

---

## Pre-Ship Backlog (29 PRE-SHIP-REQUIRED, post-POC)

- **Cat B (15)** — Determinism Leaks → `DETERMINISM_LEAK_SWEEP_LOCK`:
  inject `IDeterministicClock` into all 15 sites; fixture clock for
  tests, signed step-clock for prod.
- **Cat F (9)** — Law-15 audit on multi-film chain signers →
  `LAW15_TIER6_GIT_HISTORY_AUDIT`: `git log --oneline` per signer,
  confirm only seal commit(s); no edit commits.
- **Cat G (5)** — Stream04 GN params (3 of 5), Stream12 221-runner,
  Epic E35/E37/E50 Ns rename, ArchQuarantine CI grep,
  AudienceTwin E10 → individual lock plans, each post-POC.

---

## Documented Debts (Already Accepted — Do Not Re-Litigate)

All 19 entries (Cat A1, Cat B2, Cat C3, Cat G3, Cat H2, Cat I8) are
named in upstream task files, the substitution-debt ledger, or
locked plan docs. None blocks POC, none surprises a fair auditor.

---

## Honest Verdict (Charter Rule 12)

This codebase was designed and accelerated against a pilot
(Krishna-Arjuna-Kurukshetra). The architectural / cryptographic
layer is exceptional — 70+ green lock gates, 6-tier discipline
ladder, the multi-film operating chain (Tier 6.18–6.28) goes beyond
the AIM. **But the Half-A surface (the actual code paths that touch
asset generation, voice, render direction, narrative script) is
pilot-shaped**. The 10 Cat A literals are not minor — they are
proof that Law 2 ("13 × 17 = 221 first-class embodiments") is not
yet operationally true. A POC fired today would render a
Krishna-Arjuna shot from a "universal" pipeline, and that would be
inflation by demonstration.

**Phase U is the unconditional prerequisite.** It does not require
new architectural insight — only refactoring discipline + a Roslyn
analyzer + a registry shape that already exists in concept across
the locked plans.

Once Phase U is sealed (compile-enforced, with Tier-A gate green),
the POC can be re-evaluated. At that point the 10 Cat A blockers
collapse to zero, leaving only the POC spec finalisation and (if
applicable) Stream03 rig wiring.

---

## Brother's next decision

Pick one of:

- (a) `brother proceed phase u universal cast` — fires Phase U
  refactor under its locked trigger. Closes the 10 Cat A blockers
  and Cat G Phase U blocker. Earns the right to POC.
- (b) Define POC stage-2 spec first (single-shot text-card vs
  three-shot lipsync). Changes whether Stream03 is blocking.
- (c) Both, in parallel — Phase U scaffold drafted while brother
  finalises POC spec.

I will not fire any trigger without the verbatim phrase. Resting
state preserved.
