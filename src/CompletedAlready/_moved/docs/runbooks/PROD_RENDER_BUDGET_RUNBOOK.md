# PROD RENDER BUDGET RUNBOOK
# (P2.1 — Phase 2 Cinema First Output, per-story render-duration contract)
# Reason-trace Ns: `cinema.phase2.render-budget`
# Receipt schema:  `cinema.render-budget.attestation.v1`

This runbook is the operator-side companion to
[`src/SharedLibrary/RenderBudget/TierRenderBudgetMatrix.cs`](../../src/SharedLibrary/RenderBudget/TierRenderBudgetMatrix.cs)
and
[`src/SharedLibrary/Receipts/TierRenderBudgetAttestationReceipt.cs`](../../src/SharedLibrary/Receipts/TierRenderBudgetAttestationReceipt.cs).
It documents the **per-story render-duration contract** for the
Bharat Five-Tier cinema pipeline and the operator workflow for
verifying that every produced mp4 honours that contract.

P2.1 is the first sub-gate of Phase 2 Cinema First Output — the
parent trigger `brother lock phase 2 cinema first done` fires only
when P2.1..P2.12 are all ACK'd.

---

## §1. Per-story duration contract (locked)

The pure-static
[`TierRenderBudgetMatrix.Rows`](../../src/SharedLibrary/RenderBudget/TierRenderBudgetMatrix.cs)
is the source of truth. The P2.1 lint cross-asserts every value
against the matching `tests/IntegrationTests/FiveTier/T0*_*_Test.cs`
literal.

| StoryId | Tier | Target (s) | Tolerance (±s) | Min (s) | Max (s) |
|---|---|---|---|---|---|
| T01 News         | A | 30.0 | 2.0 | 28.0 | 32.0 |
| T02 Devotional   | A | 30.0 | 2.0 | 28.0 | 32.0 |
| T03 Motivational | A | 30.0 | 2.0 | 28.0 | 32.0 |
| T04 Storytelling | B | 60.0 | 3.0 | 57.0 | 63.0 |
| T05 Podcast      | B | 90.0 | 4.0 | 86.0 | 94.0 |
| T06 History      | B | 60.0 | 3.0 | 57.0 | 63.0 |
| T07 Mythology    | C | 30.0 | 4.0 | 26.0 | 34.0 |
| T08 Kids         | C | 30.0 | 4.0 | 26.0 | 34.0 |
| T09 Explainer    | C | 30.0 | 4.0 | 26.0 | 34.0 |

**9 stories pinned, 3 canonical tiers** (A, B, C). Sorted Ordinal by
StoryId.

T10..T13 are NOT pinned at P2.1 — they ship with their script-gen
templates at P2.2. The
[`TierRenderBudgetMatrix.DeferredStoryIds`](../../src/SharedLibrary/RenderBudget/TierRenderBudgetMatrix.cs)
array names them explicitly.

---

## §2. Operator workflow per output

Every produced mp4 must:

1. Be ffprobed for actual `durSec` (already done by
   `TierATestKit.FfprobeAsync`).
2. Be checked against
   `TierRenderBudgetMatrix.For(storyId).Honours(actualSec)`.
3. Be signed via
   `TierRenderBudgetAttestationReceiptSigner.Sign(...)` with the
   charter triple D=2753 / E=17 / N=3233 (fixture) or the prod RSA
   triple for real publishes.
4. Have its receipt JSON saved alongside the mp4 (sample sidecar
   under `samples/tier-{a|b|c}/<storyId>.budget.json`).

If `Honours(...)` returns false:
- Operator does NOT publish the output.
- The failure is reported with the row's `(target, tolerance)` pair
  and the observed `actualSec`.
- Root cause is investigated under one of P2.4 (voice-track
  stitcher) or P2.7 (Blender render dispatch) — those are the only
  two production-pipeline surfaces that control output duration.

---

## §3. Smoke probes

```powershell
# Direct slice (no docker stack required)
dotnet test tests/IntegrationTests/IntegrationTests.csproj `
  --filter "FullyQualifiedName~IntegrationTests.RenderBudget" `
  --nologo --verbosity minimal

# Full Vow-11 charter (post-P2.1 baseline expectation: +N pass,
# 44-unique baseline failure SET unchanged — T02 still flapping
# until P2.4 / P2.7 wire the trim path)
dotnet test tests/IntegrationTests/IntegrationTests.csproj `
  --filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService" `
  --nologo --verbosity minimal
```

---

## §4. Charter wiring

- Primitive: `SharedLibrary.RenderBudget.TierRenderBudgetMatrix`
  (Ns `cinema.phase2.render-budget`).
- Signed receipt:
  `SharedLibrary.Receipts.TierRenderBudgetAttestationReceipt`
  (schema `cinema.render-budget.attestation.v1`).
- Charter triple D=2753 / E=17 / N=3233 used for fixture sign +
  verify.
- Lint suite:
  `tests/IntegrationTests/RenderBudget/TierRenderBudgetMatrixTests.cs`
  cross-asserts every row against the five-tier xUnit literals +
  asserts the signed-receipt round-trip + asserts the runbook
  matrix matches the primitive.

---

## §5. Honest Deferrals (Vow-12)

1. **T02 baseline-44 failure NOT closed by P2.1.** The deterministic
   90s-vs-30s mismatch in
   `IntegrationTests.FiveTier.T02_Devotional_Reel_Test
   .Devotional_Reel_Should_Render_Within_Budget` originates in the
   voice-track stitcher (5 beats × natural-pace Sarvam TTS ≈ 18s
   each → 90s mp4). P2.1 pins the contract; the trim wiring lands
   at **P2.4 (Telugu voice-track stitcher)** and is end-to-end
   re-verified at **P2.7 (real Blender render dispatch wired)**.
   The sub-plan's earlier "baseline-44 → 43" promise for P2.1 was
   incorrect — corrected here per Vow-12.
2. **T10..T13 budgets not pinned.** The 4 missing story budgets
   ship together with their script templates at P2.2. P2.1 names
   the gap via `DeferredStoryIds = [T10,T11,T12,T13]`.
3. **Per-beat budget allocation not modelled.** P2.1 pins
   per-output total duration only. Per-beat allocation
   (`totalSec / beatCount` with TTS-trim policy) is a P2.4
   deliverable (the stitcher owns it).
4. **GPU wall-clock budget NOT pinned here.** That surface is owned
   by `SharedLibrary.Intelligence.VideoLab.RenderBudgetPlanner`
   (Innovation 5.2) — a different concern (scheduler-level
   knapsack across queued jobs).
5. **Real publication pipeline not wired.** Until P2.8
   (`OneVideoPublicationComposer.Compose(...)` callsite),
   the signed receipts produced here are sample-sidecar artefacts
   only — they do not gate any production publish path yet.
6. **Multi-nativity overlay.** N2..N17 budgets are out of scope
   for Phase 2 (Phase 2 DoD = N1 Telugu only). Multi-nativity
   budget extensions are a Phase 5 UX-overlay deliverable.

---

## §6. Phase trigger

ACK is gated on brother's verbatim phrase:

> `brother lock p2.1 render budget pinned`

Parent Phase 2 trigger (fires only when P2.1..P2.12 all ACK'd):

> `brother lock phase 2 cinema first done`
