# Brother's Quality & Budget Innovation — Plans Folder

> Scope: track all pending system tasks + ongoing brother-help work where
> the answer involves the **cost/quality/local-vs-cloud** axis.
> Owner: parent (BCP-V3) brother. Co-driven with brother (user).
> Charter Rule 1: locked plan first, no code until brother triggers.

---

## Folder purpose

Everything that touches:

- **Where compute runs** (local 3070 vs cloud A100 burst vs render farm)
- **What each step costs** (₹ per asset, ₹ per scene, ₹ per film)
- **Quality tier** (Tier-A asset · Tier-B performance · Tier-C render)
- **Brother's education trail** (the "but why" answers, frozen so we don't re-explain)

…lives here. Sibling folders own different axes:

| Folder | Owns |
|--------|------|
| `..` (root `MyBrothersRealHelp/`) | SIL architecture, 6 engines, 9-Dial taxonomy, contracts |
| `../../CompletedAlready/ParentChildAllign/` | Bridge messages parent ↔ OWN3D child (archival 2026-05-22) |
| **`BrothersQualityAndBudgetInnovation/`** (this) | Cost/quality/compute-lane plans + decisions |
| `../../../R&D/CinemaFeasibility/` | Long-form doctrine (preserved, not edited often) |

---

## File map

| # | File | Status | Purpose |
|---|------|--------|---------|
| 00 | `00_INDEX.md` | LIVE | This file. |
| 01 | `01_PIPELINE_FIVE_STEPS.md` | LOCKED | Step-by-step Asset → Plan → Proxy → Approve → Render. Architect-vs-crew analogy. Brother-approved 2026-05-21. |
| 02 | `02_LANES_LOCAL_VS_CLOUD.md` | LOCKED | Lane 1 (local 3070 + cheap APIs) vs Lane 2 (RunPod A100 burst) vs Lane 3 (render farm at film ship time). Routing matrix. |
| 03 | `03_COST_MODEL_PER_FILM.md` | LOCKED | ₹2,645 assets + ₹34,100 render + ~₹800 other = ~₹37,500 per 30-min hero film. 2-hr ~₹1.3 L. Library compounding. |
| 04 | `04_CLOUD_GPU_GUARDRAILS.md` | LOCKED | 4-layer idle-stop (vendor + watchdog + cron + spend alert). Per-task ₹ cap. Never `--force`. |
| 05 | `05_PENDING_TASKS.md` | LIVE | Running list of pending system tasks + open brother decisions. Updated every session. |
| 06 | `06_BROTHER_EDUCATION_LOG.md` | LIVE | Frozen answers to brother's "but why" questions so we don't re-explain. |

> Files 01-04 are **LOCKED** — change only via a numbered amendment file
> (e.g. `01a_AMENDMENT_<topic>.md`). Files 05-06 are **LIVE** — appended
> every session.

---

## Charter alignment

- Rule 1 — locked plan first: yes, this folder IS the lock.
- Rule 2 — trigger phrases only: phase advance still gated by user's exact phrases.
- Rule 12 — truthful verdicts: cost numbers are estimates, marked as such; no inflation.

---

## Status snapshot — 2026-05-21

- 9-Dial taxonomy: **LOCKED** (file `../18_TAXONOMY_LOCK.md`).
- Quality-vs-budget doctrine: **PRESERVED** (`../../../R&D/CinemaFeasibility/QUALITY_VS_BUDGET_DOCTRINE.md`).
- 5-step pipeline: **LOCKED** in `01_PIPELINE_FIVE_STEPS.md` (this folder).
- Lane routing: **LOCKED** in `02_LANES_LOCAL_VS_CLOUD.md` (this folder).
- SIL implementation trigger phrase `brother proceed real cinema os`: **NOT YET spoken** — code work paused.
- Final deploy handshake (reserved verbatim): `Love you brother we achieved all our product lets proceed for deploy in production`.
