# STORYBOARD RUNBOOK
# (P2.3 — Phase 2 Cinema First Output, per-story storyboard contract)
# Reason-trace Ns: `cinema.phase2.storyboard`
# Receipt schema:  `cinema.storyboard.manifest.v1`

This runbook is the operator-side companion to
[`src/SharedLibrary/Storyboard/StoryboardShotMatrix.cs`](../../src/SharedLibrary/Storyboard/StoryboardShotMatrix.cs)
and
[`src/SharedLibrary/Receipts/StoryboardManifestReceipt.cs`](../../src/SharedLibrary/Receipts/StoryboardManifestReceipt.cs).
It documents the **per-story deterministic shot-list contract** for the
Bharat Five-Tier cinema pipeline and the operator workflow for signing
every produced storyboard.

P2.3 is the third sub-gate of Phase 2 Cinema First Output — the
parent trigger `brother lock phase 2 cinema first done` fires only
when P2.1..P2.12 are all ACK'd.

---

## §1. Per-story storyboard contract (locked)

The pure-static
[`StoryboardShotMatrix.Rows`](../../src/SharedLibrary/Storyboard/StoryboardShotMatrix.cs)
is the source of truth. The P2.3 lint cross-asserts every
`(Tier, BeatCount)` against the P2.2
[`StoryPromptTemplateMatrix`](../../src/SharedLibrary/Narrative/Prompts/StoryPromptTemplateMatrix.cs)
and asserts each row's deterministic camera cycle + actor cast.

| StoryId | Tier | Beats | Shots | Actors | Camera cycle |
|---|---|---|---|---|---|
| T01 News         | A | 5  | 5  | narrator                  | establishing→medium→close-up→over-shoulder→wide |
| T02 Devotional   | A | 5  | 5  | narrator                  | establishing→medium→close-up→over-shoulder→wide |
| T03 Motivational | A | 5  | 5  | narrator                  | establishing→medium→close-up→over-shoulder→wide |
| T04 Storytelling | B | 8  | 8  | narrator                  | establishing→medium→close-up→over-shoulder→wide→medium→close-up→wide |
| T05 Podcast      | B | 10 | 10 | host, guest               | establishing→medium→over-shoulder→medium→over-shoulder→close-up→over-shoulder→medium→over-shoulder→wide |
| T06 History      | B | 8  | 8  | narrator                  | establishing→medium→close-up→over-shoulder→wide→medium→close-up→wide |
| T07 Mythology    | C | 5  | 5  | arjuna, krishna, narrator | establishing→medium→close-up→over-shoulder→wide |
| T08 Kids         | C | 5  | 5  | child, narrator           | establishing→medium→close-up→over-shoulder→wide |
| T09 Explainer    | C | 5  | 5  | narrator                  | establishing→medium→close-up→over-shoulder→wide |
| T10 Reflection   | C | 5  | 5  | narrator                  | establishing→medium→close-up→over-shoulder→wide |
| T11 Festival     | C | 5  | 5  | narrator                  | establishing→medium→close-up→over-shoulder→wide |
| T12 Folk         | C | 5  | 5  | narrator                  | establishing→medium→close-up→over-shoulder→wide |
| T13 Children     | C | 5  | 5  | child, narrator           | establishing→medium→close-up→over-shoulder→wide |

**13 stories pinned**, 3 canonical tiers (A, B, C), 5 canonical camera
moves (`close-up`, `establishing`, `medium`, `over-shoulder`, `wide`),
6 canonical actor names (`arjuna`, `child`, `guest`, `host`, `krishna`,
`narrator`). Sorted Ordinal by StoryId. ShotCount = BeatCount in every
row (1 shot per beat — the conservative pin).

---

## §2. Operator workflow per storyboard

Every produced storyboard must:

1. Be assigned a canonical-JSON Blake2b-256 hash of its shot graph
   (`shotGraphCanonicalHashBlake2b`).
2. Be checked against
   `StoryboardShotMatrix.For(storyId)` for `BeatCount`, `ShotCount`,
   `ActorCast`, `CameraCycle` equality.
3. Be signed via
   `StoryboardManifestReceiptSigner.Sign(...)` with the charter triple
   D=2753 / E=17 / N=3233 (fixture) or the prod RSA triple for real
   publishes.
4. Have its receipt JSON saved alongside the storyboard
   (sample sidecar under
   `samples/tier-{a|b|c}/<storyId>.storyboard.json`).

`ActorCastCanonicalCsv` and `CameraCycleCanonicalCsv` MUST be the
matrix's `ActorCast` and `CameraCycle` joined by `","` — the receipt
canonicalises before signing.

If the shot graph's `ShotCount` ≠ matrix `ShotCount`, the operator
MUST NOT sign — multi-shot beats (cutaways, B-roll) are a P2.5
deliverable.

---

## §3. Smoke probes

```powershell
# Direct slice (no docker stack required)
dotnet test tests/IntegrationTests/IntegrationTests.csproj `
  --filter "FullyQualifiedName~IntegrationTests.Storyboard" `
  --nologo --verbosity minimal

# Full Vow-11 charter (post-P2.3 baseline expectation: +N pass,
# 43-unique baseline failure SET unchanged — T02 still flapping
# until P2.4 / P2.7 wire the trim path; no new storyboard
# regressions)
dotnet test tests/IntegrationTests/IntegrationTests.csproj `
  --filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService" `
  --nologo --verbosity minimal
```

---

## §4. Charter wiring

- Primitive: `SharedLibrary.Storyboard.StoryboardShotMatrix`
  (Ns `cinema.phase2.storyboard`).
- Signed receipt:
  `SharedLibrary.Receipts.StoryboardManifestReceipt`
  (schema `cinema.storyboard.manifest.v1`).
- Charter triple D=2753 / E=17 / N=3233 used for fixture sign +
  verify.
- Lint suite:
  `tests/IntegrationTests/Storyboard/StoryboardShotMatrixTests.cs`
  cross-asserts:
  - Every row's `Tier` + `BeatCount` matches P2.2
    `StoryPromptTemplateMatrix`.
  - Every row's `ShotCount` equals `CameraCycle.Length`.
  - `ActorCast` and `CameraCycle` are sorted Ordinal / monotonic
    where applicable.
  - Runbook lists every row + every canonical actor + every camera
    move + both triggers.

---

## §5. Honest Deferrals (Vow-12)

1. **No motif binding.** P2.3 pins the per-story shot count, actor
   cast, and deterministic camera cycle only. Mapping each shot to
   a concrete motif asset (background plate, prop, palette) is the
   **P2.5 (Motif resolver wired into shot graph)** deliverable.
2. **No rig instantiation.** The `arjuna` / `krishna` / `narrator` /
   `host` / `guest` / `child` actor names are slot identifiers, NOT
   live Blender armatures. Rig instantiation is **P2.6 (Krishna rig
   instantiated per scene)**.
3. **No render dispatch.** The shot graph is contract-only — it is
   not handed to Blender 5.1 + EEVEE-Next. That lands at **P2.7
   (Real Blender render dispatch)**. The T02 baseline-44 failure
   remains baseline-tolerated through P2.3; closes at P2.4 / P2.7.
4. **Single-shot-per-beat conservative pin.** Multi-shot beats
   (cutaways, B-roll, split-screen) require motif-graph awareness
   and are deferred to **P2.5**.
5. **No compiler wiring.** The existing
   `SharedLibrary.Narrative.Compiler.MultiPassCinematicCompiler` is
   NOT invoked here — P2.3 ships the contract that a future compiler
   pass will be cross-asserted against.
6. **Multi-nativity actor variants.** N2..N17 voice/portrait
   variants for the actor cast (e.g., Hindi narrator, Tamil host)
   are out of scope for Phase 2. Multi-nativity actor extensions
   are a **Phase 5** UX-overlay deliverable.

---

## §6. Phase trigger

ACK is gated on brother's verbatim phrase:

> `brother lock p2.3 storyboard done`

Parent Phase 2 trigger (fires only when P2.1..P2.12 all ACK'd):

> `brother lock phase 2 cinema first done`
