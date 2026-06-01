# P2.11 — ALL-13 First-Output Runbook

**Ns:** `cinema.phase2.all-stories-first-output`
**Per-story Ns:** `cinema.phase2.story-first-output`
**Schema:** `cinema.all-stories-first-output.manifest.v1`
**Trigger pair:**
- `brother proceed p2.11 all 13 done`
- `brother lock p2.11 all 13 done`

P2.11 generalizes the P2.10 T01 anchor — same orchestration shape
(gate → shots → mux) — to all 13 canonical stories pinned by P2.3
`StoryboardShotMatrix.CanonicalStoryIds` (T01..T13, Ordinal-sorted).

## 1. Charter half (deterministic, in-band)

`StoryFirstOutputMatrix.Plan(storyId)` fuses:
- P2.9 `LegalPublishGateMatrix.Plan(storyId)` (1 gate step)
- P2.7 `BlenderShotDispatchMatrix.PlanAll(storyId)` (N shot steps)
- P2.8 `StoryOutputBundleMatrix.Plan(storyId)` (1 mux step)

Per-story step count = 1 + N + 1 (where N = `StoryboardShotMatrix.For(storyId).ShotCount`).

ExecutionOrderCanonical (per-story) follows the same pipe-joined
`kind:key` shape as the P2.10 T01 anchor.

`AllStoriesFirstOutputMatrix.PlanAll()` returns 13 per-story plans
sorted Ordinal, plus a canonical roll-up + `AggregateOrchestrationHashHex`.

**T01 equivalence pin:** For storyId="T01", every hash and the
ExecutionOrderCanonical produced by `StoryFirstOutputMatrix.Plan("T01")`
match the P2.10 `T01FirstOutputMatrix.Plan()` anchor byte-for-byte —
charter-pinned by tests.

## 2. Signed acceptance manifest

`AllStoriesFirstOutputManifestReceipt`:
- Schema: `cinema.all-stories-first-output.manifest.v1`
- Sign: Blake2b-256 canonical-JSON hash → `RsaModularSign.Sign`
  (textbook RSA, fixture triple D=2753, E=17, N=3233)
- Verify: manual `BigInteger.Parse("0"+sigHex) → ModPow == expectedMsg`

Tamper paths covered by tests: StoryCount,
PerStoryHashesCanonical, AggregateOrchestrationHashHex, TotalShots,
TotalFrames, AllGatesAllowPublish.

## 3. Live half — NOT in P2.11

P2.11 ships **no new Live runner**. To execute the 13 plans on a
Blender-equipped box, the operator invokes the existing P2.10
`T01FirstOutputRunner` (or its T02..T13 equivalents — deferred to
P2.12 ops cookbook) once per `StoryFirstOutputMatrix.Plan(storyId)`.

## 4. Smoke probes

- Slice gate (Vow-11):
  ```
  dotnet test tests/IntegrationTests/IntegrationTests.csproj \
    --filter "FullyQualifiedName~AllStoriesFirstOutput&FullyQualifiedName!~Live" \
    --nologo -v minimal
  ```
- Full charter (Vow-11):
  ```
  dotnet test --filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService" --nologo -v minimal
  ```

## 5. Wiring

Upstream (must remain green):
- P2.3 StoryboardShotMatrix (13-row authority)
- P2.7 BlenderShotDispatchMatrix.PlanAll
- P2.8 StoryOutputBundleMatrix.Plan
- P2.9 LegalPublishGateMatrix.Plan (13/13 PASS today)
- P2.10 T01FirstOutputMatrix (T01 anchor — equivalence guarantee)

Downstream:
- P2.12 signed Phase-2 acceptance (file-hash table + run reports
  for the 13 Live mp4s).

## 6. Honest deferrals (Vow-12)

1. Final-output bytes-hashes NOT charter-pinned (mirrors P2.7 #1
   and P2.10 #1 — Blender output is not bit-stable across drivers).
2. No new Live runner shipped in P2.11.
3. No per-story retry / parallel-fan-out scheduler.
4. No GPU scheduling / device pinning.
5. No pixel-diff regression check on the 13 mp4s.
6. No audio mux (all 13 currently silent reels).
7. No revocation hook on the legal gate (evaluates once at plan time).
8. HTTP env-flake band of 63 failures carries forward from P2.7.

## 7. Triggers (verbatim, no paraphrase)

- Start:   `brother proceed p2.11 all 13 done`
- Seal:    `brother lock p2.11 all 13 done`
