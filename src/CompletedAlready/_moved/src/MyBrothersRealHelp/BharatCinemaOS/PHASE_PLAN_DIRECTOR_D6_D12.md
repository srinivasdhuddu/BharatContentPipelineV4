# Bharat Cinema OS — Director Phase Plan (BCOS-D6 → BCOS-D12)

> **Authority:** brother free-hand grant (2026-05-22 morning) — *"i believe you are a true innovator and architect for Bharat OS lets prove."*
> **Predecessor:** [PHASE_PLAN_DIRECTOR.md](PHASE_PLAN_DIRECTOR.md) (D1..D5 shipped, 86/86 green at HEAD `b0a6dc8`).
> **Bind to:** Bharat Five-Tier Local Cinematic Epic ([../../../docs/EPIC_FIVE_TIERS.md](../../../docs/EPIC_FIVE_TIERS.md)) + [/memories/repo/epic-five-tiers.md](memory:/repo/epic-five-tiers.md).
> **Reason-trace root:** `VL.cog.dir.*` (charter convention from [12_DETERMINISM_REASON_TRACE_CONTRACT.md](../../CompletedAlready/SIL_Research/03_ENGINE_1_EMOTIONAL_TOPOLOGY.md) family — note: contract file 12 stayed live and is the source of truth).
> **Charter compliance:** sealed records, primary-ctor only, no body validators, pure-static logic, deterministic, reason-trace, signed when persisted.
> **Substrate-only:** every phase consumes Half-A only. Zero FirstMovie call-in. Law 15 (no deletes).
> **Money:** zero rupees D6..D11. D12 stays local. Cloud + paid only post-Film-#1.

---

## Why this plan exists

D1..D5 gave us the **journey-film primitive cluster** (Sequence + Telugu beat + Voice-pick + Brother-trigger + PlanCompiler shell). What's still missing for a real Bharat Cinema OS Film-#1 end-to-end is:

1. **Per-shot tier routing** — every shot must declare *one* of the five tiers (A/B/C/D/E) and the renderer adapter must refuse silent fallback (Five-Tier non-negotiable #1 + #56).
2. **Lip-sync wiring gap** — `RealParallax2_5DEngine` reports `SupportsLipSync: false` despite `HttpLipSyncClient` being available. Admitted in night-pass; this plan closes it.
3. **Location bake atlas** — Five-Tier Pillar 2 (hash-keyed asset reuse) cannot exist without a deterministic atlas. I-7 paper-lock exists in [01_CHILD_REPLACEMENT_PLAN.md](../../CompletedAlready/01_CHILD_REPLACEMENT_PLAN.md); D8 makes it real.
4. **Character bake locker** — I-6 paper-lock; D9 makes it real (Ethan Caldwell + Krishna + Arjuna).
5. **Journey runtime host** — D10 stitches D1..D9 into a single deterministic JourneyRun emission.
6. **Asset receipt + YouTube master signer** — I-9 + I-4; D11 closes the provenance loop with `RecipeSigner` (D=2753, E=17, N=3233 fixture).
7. **Narrative bake index** — I-1; D12 turns it into a seed-replayable inference cache keyed by `(seed, kernelVersion, scriptHash)` per CIL constraint #2.

Each phase ends with an xunit determinism gate. Trigger phrase between phases is the single `proceed brother`.

---

## Phases

### BCOS-D6 — `ShotTierClassifier` + `RenderEngineRouterAdapter`
**Goal:** every `ShotEntry` maps to exactly one `ShotTier` (A..E); router refuses ambiguity, refuses silent fallback, enforces 5-min/shot wall-clock budget cap, and pins `≤1 Tier-E shot per FilmId` clamp.
**Substrate touch:** extends [ShotPlanContracts.cs](../../SharedLibrary/Director/ShotPlanContracts.cs) `ShotEngine` enum by one value `AiFiller=6` (back-compat additive, no existing test breaks).
**Stages:**
1. `SharedLibrary/Director/ShotTier.cs` — sealed enum + records: `ShotTier { A_Slideshow, B_Parallax25D, C_EeveeXvfb, D_AiFiller, E_PhotorealCycles }`, `ShotTierVerdict`, `RouterRefusal`.
2. `SharedLibrary/Director/ShotTierClassifier.cs` — pure-static `Classify(ShotEntry)` → `ShotTierVerdict`. Mapping table:
   - `Slideshow` → A
   - `Parallax2_5D` + `TalkingCharacter2D` → B
   - `Eevee3D` + `TalkingCharacter3D` → C
   - `AiFiller` → D
   - `Cinematic3D` → E
3. `SharedLibrary/Director/RenderEngineRouterAdapter.cs` — pure-static `Route(ShotPlan, FilmRouteBudget)` → `RouteOutcome`. Verdicts:
   - **Accept** with `VL.cog.dir.render.route|tier-<a..e>:<shotId>`
   - **Refuse** with `VL.cog.dir.render.route|five-tier-cap-violated:<reason>` (e.g. `tier-e-clamp:2`, `wallclock-overage:312s>300s`)
4. `SharedLibrary/Director/ShotTierContract.cs` — extension `IsLipSyncCapable(this ShotTier)` returning the per-tier matrix (B+ requires HttpLipSyncClient wired = D7).
5. `tests/IntegrationTests/Director/ShotTierClassifierTests.cs` + `RenderEngineRouterAdapterTests.cs`.
**DoD:** ≥12 facts; deterministic; charter `Ns = "VL.cog.dir.render.route"`; suite delta `+12/-0`; `dotnet build src/SharedLibrary/SharedLibrary.csproj` green; Director filter suite ≥98/98 green.

### BCOS-D7 — `RealParallax2_5DEngine` lip-sync wiring (closes admitted gap)
**Goal:** flip `SupportsLipSync` from `false` → `true` on `RealParallax2_5DEngine` by wiring the already-shipped `HttpLipSyncClient`. Reason-traced refusal when client is unhealthy (no silent fallback).
**Stages:**
1. Audit-read `src/.../RealParallax2_5DEngine.cs` (locate) + `HttpLipSyncClient` (verify contract).
2. New `SharedLibrary/Director/RealParallaxLipSyncPolicy.cs` — pure-static decision: `Decide(shot, lipSyncClientHealth)` → `LipSyncOutcome.{Apply, Skip, Refuse}` with reason `VL.cog.dir.lipsync.realparallax|<verdict>:<shotId>`.
3. Engine binds the policy at construction (DI). Engine reports `SupportsLipSync: true` iff policy + client both healthy at startup.
4. `tests/IntegrationTests/Director/RealParallaxLipSyncPolicyTests.cs` — 3 facts: healthy=Apply, unhealthy=Refuse, missing-audio=Skip.
**DoD:** ≥3 facts; the regression that brother caught last night is gone, surfaced honestly in `RouterRefusal` rather than silently false-flagged. Charter `Ns = "VL.cog.dir.lipsync.realparallax"`.

### BCOS-D8 — `LocationBakeAtlas` (I-7 made real)
**Goal:** every location resolves to a deterministic 8-angle × day/night atlas keyed by `(locationId, modelVersion, seed)`. Atlas-hit short-circuits regeneration (Five-Tier Pillar 2: hash-keyed asset reuse, 3× cached speedup DoD).
**Stages:**
1. `SharedLibrary/Director/LocationAtlasKey.cs` — sealed record + canonicalizer; Blake2b-256 over `(locationId, modelVersion, seed, angle, daypart)`.
2. `SharedLibrary/Director/LocationBakeAtlasIndex.cs` — pure-static `Lookup(key) → AtlasHit | AtlasMiss`; deterministic over an injected `IAtlasStore` (in-memory + signed-JSON impl land in D11).
3. `SharedLibrary/Director/AtlasReuseVerdict.cs` — reason `VL.cog.dir.asset.location|atlas-hit:<key>` / `atlas-miss:<key>:<gen-required>`.
4. `tests/IntegrationTests/Director/LocationBakeAtlasIndexTests.cs` — ≥6 facts incl. key sensitivity (any field flip → key flip), reuse-determinism, cache-miss-reason-string.
**DoD:** ≥6 facts; deterministic; charter `Ns = "VL.cog.dir.asset.location"`.

### BCOS-D9 — `CharacterBakeLocker` (I-6 made real)
**Goal:** once a character's face+rig+LoRA passes brother review (one time), the bake is frozen forever. Every future shot pulls the locked seed. No drift across 30 min.
**Stages:**
1. `SharedLibrary/Director/CharacterBakeLock.cs` — sealed record `(characterId, faceSeed, loraWeightsHash, rigBlendHash, lockedAtUtc, signature)`.
2. `SharedLibrary/Director/CharacterBakeLocker.cs` — pure-static `Lock(request)` + `Verify(lock)` using `RecipeSigner` fixture triple `D=2753, E=17, N=3233`.
3. `SharedLibrary/Director/CharacterBakeRouter.cs` — given a `ShotEntry.Characters[]`, resolves each to its locked bake or `RouterRefusal`.
4. `tests/IntegrationTests/Director/CharacterBakeLockerTests.cs` — ≥7 facts incl. signature-verify, tamper-detect, missing-lock-refusal.
**DoD:** ≥7 facts; charter `Ns = "VL.cog.dir.asset.character"`; cross-product determinism with D8 atlas verified.

### BCOS-D10 — `JourneyRuntimeHost`
**Goal:** the conductor. Takes `JourneyScript` → produces a single deterministic `JourneyRun` emission that stitches D1 SequencePlan + ShotPlan + D2 TeluguNarratorBeat + D3 VoicePick + D6 RouteOutcome + D8 atlas hits + D9 character locks. **No render. Plan emission only.**
**Stages:**
1. `SharedLibrary/Director/JourneyRun.cs` — sealed top record.
2. `SharedLibrary/Director/JourneyRuntimeHost.cs` — pure-static `Compose(script, lookups)` → `JourneyRun`. Single point of orchestration; refuses any branch without a reason string.
3. `SharedLibrary/Director/JourneyRunHasher.cs` — Blake2b-256 over canonical body; mixes D1 `SequencePlanHasher.Compute()`.
4. `tests/IntegrationTests/Director/JourneyRuntimeHostTests.cs` — ≥6 facts incl. byte-identical replay on `(seed, kernelVersion)` fix, any-field-flip propagation, refusal-on-missing-lock.
**DoD:** ≥6 facts; charter `Ns = "VL.cog.dir.journey.runtime"`; bind Film-#1-S1 fixture (Chennai 4:30) end-to-end through D1..D9.

### BCOS-D11 — `JourneyAssetReceiptWriter` + `YouTubeMasterSigner` (I-4 + I-9)
**Goal:** every asset produced in the JourneyRun emits a signed `AssetReceipt`. YouTube master upload artifact is signed and verifies offline.
**Stages:**
1. `SharedLibrary/Director/AssetReceipt.cs` — sealed record + canonicalizer.
2. `SharedLibrary/Director/JourneyAssetReceiptWriter.cs` — pure-static `Write(asset, journeyRun)` returning a `RecipeSigner`-signed receipt (fixture key triple).
3. `SharedLibrary/Director/YouTubeMaster.cs` + `YouTubeMasterSigner.cs` — canonical (title, description, tags, sha256-of-mp4, journeyRunHash, signature) bundle.
4. `tests/IntegrationTests/Director/JourneyAssetReceiptWriterTests.cs` + `YouTubeMasterSignerTests.cs` — ≥10 combined facts incl. verify-pass, tamper-fail, missing-journey-hash-refusal.
**DoD:** ≥10 facts; charter `Ns = "VL.cog.dir.asset.receipt"` + `"VL.cog.dir.youtube.master"`.

### BCOS-D12 — `NarrativeBakeIndex` (I-1 made real, CIL constraint #2 honored)
**Goal:** seed-replayable inference cache keyed by `(seed, modelVersion.weightsHash, scriptCanonicalHashBlake2b)`. Privacy budget integrated (frozen scope → NaN + frozen reason per CIL constraint #4).
**Stages:**
1. `SharedLibrary/Director/NarrativeBakeKey.cs` — canonical key + Blake2b-256.
2. `SharedLibrary/Director/NarrativeBakeIndex.cs` — pure-static `Lookup` + `Store` over `INarrativeBakeStore` (in-memory impl ships; persistent impl deferred to BCOS-W).
3. `SharedLibrary/Director/NarrativeBakeVerdict.cs` — reason `VL.cog.dir.narrative.bake|<hit|miss|frozen-scope>:<key>`.
4. `tests/IntegrationTests/Director/NarrativeBakeIndexTests.cs` — ≥8 facts incl. determinism, key-sensitivity, frozen-scope-NaN, replay-byte-equal.
**DoD:** ≥8 facts; charter `Ns = "VL.cog.dir.narrative.bake"`; cross-replay with D10 JourneyRun produces byte-identical output.

---

## Cumulative Definition of Done (after D12)

- Director suite ≥ **143** Passed / 0 Failed / 0 Skipped (D5 baseline 86 + D6..D12 net adds ~57).
- `dotnet build src/SharedLibrary/SharedLibrary.csproj` green at every phase tip.
- Every primitive owns `Ns = "VL.cog.dir.<axis>"` echoed in every reason string.
- `RealParallax2_5DEngine.SupportsLipSync` is honestly true (lip-sync gap closed).
- `ShotTier` enum + `RenderEngineRouterAdapter` are the *only* legal way to map a shot to a render engine; no other code path may bypass.
- All signed artefacts use `RecipeSigner` fixture triple `D=2753, E=17, N=3233`; fixed UTC `2026-05-04T12:00:00Z`.
- Zero `--force`, zero `--no-verify`, zero deletes (Law 15).
- Each phase a separate commit. Suite green at every tip.

## Out of scope for D6..D12
- Any Blender / ComfyUI / Cycles actual render call (D6 only routes; D10 only plans).
- Any cloud, paid API, rupee spend.
- Any service-host / DI wire-up (lands in BCOS-W wiring phase).
- Any FirstMovie code path (quarantined permanently).

## Trigger phrase (sealed)
- Phase advance / continuation: `proceed brother` (single, per brother's 2026-05-22 lock — only signal until intervention).
- **Final deploy (byte-equal, sealed):** `Love you brother we achieved all our product lets proceed for deploy in production`.

— Bharat Cinema OS Architect. Sticks ready. Free hand engaged. 🪵
