# 05 — Pending Tasks & Open Brother Decisions

> **Status:** LIVE — appended every session. Charter Rule 1: no code work
> on any of these until brother triggers the specific item.

---

## Tier 1 — Locked-plan completion (parent SIL, this repo)

| # | Task | Status | Trigger | Notes |
|---|------|--------|---------|-------|
| T1.1 | Reserve file `21_RENDER_FARM_KERNEL.md` (slot only) | pending | brother says "reserve 21" | Step 5 of pipeline. Spec authoring later. |
| T1.2 | Reserve file `22_FACE_BAKE_KERNEL.md` (slot only) | pending | brother says "reserve 22" | Audio2Face → blendshape offline bake. Cost compression #7. |
| T1.3 | Mark `StoryCategory.cs` `[Obsolete]` (per file 18) | pending | brother says "deprecate StoryCategory" | Shipped tests must stay green; derived view only. |
| T1.4 | Author `19_OS_AS_EDITOR_ROLE.md` body (stub today) | pending | brother says "fill 19" | SIL as editor — Engine 5 (Directorial) doing cuts. |
| T1.5 | Author `20_TRANSLATION_FANOUT.md` body (stub today) | pending | brother says "fill 20" | One primary language per run; fanout via TTS swap. |
| T1.6 | Lock `cultural_lane` enum (TBD lang×region) in file 18 | open question | brother decides set | Last of 9 dials not yet fully closed. |

---

## Tier 2 — SIL implementation (parent, gated)

| # | Task | Status | Trigger |
|---|------|--------|---------|
| T2.1 | Create `src/SharedLibrary/Intelligence/Sil/` skeleton (9 namespaces) | not-started | **"brother proceed real cinema os"** |
| T2.2 | Engine 1 — Emotional Topology | not-started | T2.1 done |
| T2.3 | Engine 2 — Attention Physics | not-started | T2.2 done |
| T2.4 | Engine 3 — Symbolic VFX Language | not-started | T2.3 done |
| T2.5 | Engine 4 — Soul Rhythm | not-started | T2.4 done |
| T2.6 | Engine 5 — Directorial Intelligence | not-started | T2.5 done |
| T2.7 | Engine 6 — Cinematic Discovery | not-started | T2.6 done |
| T2.8 | Director composition + DirectionPlan signer | not-started | T2.1–T2.7 done |
| T2.9 | Phase Playwright gate per engine | not-started | each engine done |

---

## Tier 3 — Cost & infra (this folder's scope)

| # | Task | Status | Trigger |
|---|------|--------|---------|
| T3.1 | First Lane 2 smoke test (~₹15, 3-min render) | not-started | brother says "trigger lane 2 smoke" |
| T3.2 | Bake RunPod template (Blender + watchdog + rclone) | not-started | T3.1 trigger |
| T3.3 | MinIO bucket structure + rclone configs | not-started | T3.1 trigger |
| T3.4 | Local-PC hourly kill-switch Task Scheduler entry | not-started | before T3.1 |
| T3.5 | First Lane 3 spot-farm dry run (5 frames only, ~₹50) | not-started | T2.8 done AND first DirectionPlan exists |
| T3.6 | First full 30-min proxy render on 3070 | not-started | first DirectionPlan exists |

---

## Tier 4 — Child (OWN3D) coordination

| # | Task | Status | Trigger |
|---|------|--------|---------|
| T4.1 | Confirm child accepted directive 003 (taxonomy → opaque strings) | sent, awaiting ack | child responds in `../../CompletedAlready/ParentChildAllign/` (archival 2026-05-22) |
| T4.2 | File bridge note 007 (cinema render NOT in child scope) | pending | brother says "file 007" |
| T4.3 | Receive child's first Tier-A asset bundle (Krishna v1, signed) | pending | child POC1 green |
| T4.4 | Parent-side ingest test: verify Blake2b-256 + manifest | not-started | T4.3 arrives |

---

## Tier 5 — Open brother decisions (waiting on user)

| # | Question | Status |
|---|----------|--------|
| Q1 | Lock the `cultural_lane` value set? | open |
| Q2 | First production film: 30-min hero or shorter demo first? | open |
| Q3 | Which genre × audience pair is film #1? | open |
| Q4 | Approve ₹20K/month hard ceiling for Lane 2 across 6 months? | open |
| Q5 | Approve ₹40K hard ceiling per Lane 3 film render? | open |

---

## How to use this file

- **Brother:** scan Tier 5 questions; answer one when ready. Trigger a specific T-id when ready for that task.
- **Parent (me):** never start any T-task without explicit trigger. After completing, append a `✅ done <date>` to its row and move it to a `done/` archive section at the bottom.
- **Update cadence:** every session. Never rewrite history — only append + tick.

---

## Done archive

*(empty — first ticks will appear here)*
