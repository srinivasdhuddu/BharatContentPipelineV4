# SCRIPT GEN RUNBOOK
# (P2.2 — Phase 2 Cinema First Output, per-story prompt-template contract)
# Reason-trace Ns: `cinema.phase2.script-gen`
# Receipt schema:  `cinema.script.manifest.v1`

This runbook is the operator-side companion to
[`src/SharedLibrary/Narrative/Prompts/StoryPromptTemplateMatrix.cs`](../../src/SharedLibrary/Narrative/Prompts/StoryPromptTemplateMatrix.cs)
and
[`src/SharedLibrary/Receipts/ScriptManifestReceipt.cs`](../../src/SharedLibrary/Receipts/ScriptManifestReceipt.cs).
It documents the **per-story deterministic prompt-template contract**
for the Bharat Five-Tier cinema pipeline and the operator workflow for
signing every generated script.

P2.2 is the second sub-gate of Phase 2 Cinema First Output — the
parent trigger `brother lock phase 2 cinema first done` fires only
when P2.1..P2.12 are all ACK'd.

---

## §1. Per-story prompt + budget contract (locked)

The pure-static
[`StoryPromptTemplateMatrix.Rows`](../../src/SharedLibrary/Narrative/Prompts/StoryPromptTemplateMatrix.cs)
is the source of truth. The P2.2 lint cross-asserts every
`(Tier, TargetDurationSec, ToleranceSec)` against the P2.1
[`TierRenderBudgetMatrix`](../../src/SharedLibrary/RenderBudget/TierRenderBudgetMatrix.cs)
for T01..T09 and against the FiveTier xUnit `BeatCount` literals for
T01..T09 (T10..T13 are newly pinned here per P2.1
DeferredStoryIds).

| StoryId | Tier | Genre        | Target (s) | Tol (±s) | Beats |
|---|---|---|---|---|---|
| T01 News         | A | news         | 30.0 | 2.0 | 5  |
| T02 Devotional   | A | devotional   | 30.0 | 2.0 | 5  |
| T03 Motivational | A | motivational | 30.0 | 2.0 | 5  |
| T04 Storytelling | B | storytelling | 60.0 | 3.0 | 8  |
| T05 Podcast      | B | podcast      | 90.0 | 4.0 | 10 |
| T06 History      | B | history      | 60.0 | 3.0 | 8  |
| T07 Mythology    | C | mythology    | 30.0 | 4.0 | 5  |
| T08 Kids         | C | kids         | 30.0 | 4.0 | 5  |
| T09 Explainer    | C | explainer    | 30.0 | 4.0 | 5  |
| T10 Reflection   | C | reflection   | 30.0 | 4.0 | 5  |
| T11 Festival     | C | festival     | 30.0 | 4.0 | 5  |
| T12 Folk         | C | folk         | 30.0 | 4.0 | 5  |
| T13 Children     | C | children     | 30.0 | 4.0 | 5  |

**13 stories pinned**, 3 canonical tiers (A, B, C), 13 distinct
genres. Sorted Ordinal by StoryId.

T10..T13 are **newly established** at P2.2 per P2.1
`DeferredStoryIds`. They live in the Tier-C creative-short slot
(30s ± 4s, 5 beats) — matching T07..T09. They do not yet have
FiveTier `T1X_*_Reel_Test.cs` end-to-end coverage; that lands at
**P2.11 (Generate remaining 12 (T02..T13))**.

The prompt skeleton is deterministic — operator passes a `topic`,
the matrix renders the full prompt with `{storyId}`, `{genre}`,
`{beatCount}`, `{targetSec}` slot-filled:

```
[bharat-cinema|story={storyId}|genre={genre}|beats={beatCount}|target={targetSec}s]
Topic: {topic}
Produce exactly {beatCount} beats. Each beat: one sentence of
Bharat-native narration in N1-Telugu register, suitable for
natural-pace Sarvam TTS. Total spoken duration target {targetSec}
seconds. Deterministic, no improvisation.
```

---

## §2. Operator workflow per script

Every generated script must:

1. Be produced via the deterministic prompt skeleton — operator
   calls `StoryPromptTemplateMatrix.RenderPrompt(storyId, topic)`.
   No improvisation around the slot-fill structure.
2. Be assigned a canonical-JSON Blake2b-256 hash
   (`scriptCanonicalHashBlake2b`).
3. Be signed via
   `ScriptManifestReceiptSigner.Sign(...)` with the charter triple
   D=2753 / E=17 / N=3233 (fixture) or the prod RSA triple for real
   publishes.
4. Have its receipt JSON saved alongside the script
   (sample sidecar under
   `samples/tier-{a|b|c}/<storyId>.script.json`).

The receipt pins:

- `storyId`, `tier`, `genre`
- `targetDurationSec`, `toleranceSec`, `beatCount`
- `promptTemplateHashBlake2b` — Blake2b of the matrix template,
  protects against template-drift.
- `scriptCanonicalHashBlake2b` — Blake2b of the generated script
  canonical bytes.
- `generatedAtUtcIso`, `operatorId`.

If `BeatCount` of the generated script ≠ matrix `BeatCount`, the
operator MUST NOT sign — the LLM hallucinated an extra beat or
dropped one. Investigate before retrying.

---

## §3. Smoke probes

```powershell
# Direct slice (no docker stack required)
dotnet test tests/IntegrationTests/IntegrationTests.csproj `
  --filter "FullyQualifiedName~IntegrationTests.ScriptGen" `
  --nologo --verbosity minimal

# Full Vow-11 charter (post-P2.2 baseline expectation: +N pass,
# 43-unique baseline failure SET unchanged — T02 still flapping
# until P2.4 / P2.7 wire the trim path; no new script-gen
# regressions)
dotnet test tests/IntegrationTests/IntegrationTests.csproj `
  --filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService" `
  --nologo --verbosity minimal
```

---

## §4. Charter wiring

- Primitive:
  `SharedLibrary.Narrative.Prompts.StoryPromptTemplateMatrix`
  (Ns `cinema.phase2.script-gen`).
- Signed receipt:
  `SharedLibrary.Receipts.ScriptManifestReceipt`
  (schema `cinema.script.manifest.v1`).
- Charter triple D=2753 / E=17 / N=3233 used for fixture sign +
  verify.
- Lint suite:
  `tests/IntegrationTests/ScriptGen/StoryPromptTemplateMatrixTests.cs`
  cross-asserts:
  - T01..T09 `(Tier, Target, Tolerance)` matches P2.1
    `TierRenderBudgetMatrix`.
  - T01..T09 `BeatCount` matches FiveTier xUnit literal.
  - T10..T13 budgets match the rows P2.1 named as
    `DeferredStoryIds`.
  - Runbook lists every row + every genre + the two triggers.

---

## §5. Honest Deferrals (Vow-12)

1. **No real LLM call.** P2.2 pins the deterministic prompt
   skeleton + the receipt contract only. The actual model-side
   call (which provider, which weights, retry/backoff) is owned by
   later phases and is NOT scoped to P2.2.
2. **No storyboard expansion.** Converting a script into a
   shot-graph (per-beat camera, motif, rig poses) is the
   **P2.3 (Storyboard → shot-list traversal)** deliverable.
3. **No per-beat voice trim.** Per-beat budget allocation +
   TTS-trim policy is the **P2.4 (Telugu voice-track stitcher)**
   deliverable. The T02 baseline-44 failure remains baseline-
   tolerated through P2.2; it flips green at P2.4 / P2.7.
4. **T10..T13 lack end-to-end coverage.** Their templates + budgets
   are pinned here, but there are no `T1X_*_Reel_Test.cs` FiveTier
   tests yet. Those land at **P2.11 (Generate remaining 12)**.
5. **Real publication pipeline not wired.** Until **P2.8
   (`OneVideoPublicationComposer.Compose(...)` callsite)**, the
   signed script receipts produced here are sample-sidecar
   artefacts only — they do not gate any production publish path.
6. **Multi-nativity prompt overlays.** N2..N17 register variants
   (Hindi, Tamil, Kannada, etc.) are out of scope for Phase 2
   (Phase 2 DoD = N1 Telugu only). Multi-nativity prompt
   extensions are a **Phase 5** UX-overlay deliverable.

---

## §6. Phase trigger

ACK is gated on brother's verbatim phrase:

> `brother lock p2.2 script gen done`

Parent Phase 2 trigger (fires only when P2.1..P2.12 all ACK'd):

> `brother lock phase 2 cinema first done`
