# N31 — ORGANISE MASTER LOCKED PLAN — 2026-05-31

> **Scope-grant (brother, verbatim):**
> "now organise yourself from Mybrothermemory and work for all the work pls and ill be not available for couple of hours and take ownership and dont slipt or make mistakes again and ensure you are true innovator and best architect pls"
>
> **Standing mandate (verbatim, never paraphrased):** "no compromise for universal cinema os and no hardcoded".
>
> **What this grant IS:** explicit multi-hour delegation to organise from `src/MyBrotherMemory/`, address gaps I just audited, execute disciplined waves.
>
> **What this grant is NOT:**
> - NOT a D4 trigger (5 promise holds intact across N26.3→N30.1; not lifted this turn).
> - NOT a Stage-2 trigger (exact phrase `"brother development is completed for all cinema os"` required).
> - NOT a final-deploy trigger.
> - NOT a license for typist motion, inflation, or substrate skipping.

---

## 0. HEAD + Inheritance

- HEAD: `c056e68` (N30.3 sealed, D9-new Live cross-tenant scene-mix rejection closed).
- Build: 0E (243W baseline). SD: 2305. IT: 8226 standard-filter green.
- Ladder: substrate-complete + Live-proven + cross-tenant-rejection symmetric (frame N26 / scene N30).
- 5 Phase-U seams + 6th nativity seam all at N≥2/3 (story-agnostic, never recompromised).
- D4 promise count: 5 (HELD).

## 1. Honest-state audit findings carried into N31

From my own brutal census run today:

| Cat | Finding | Severity |
|-----|---------|----------|
| A | Forbidden literals = 0 leaks | ✅ closed |
| B | Non-det 449 sites (DateTime 220 + DTO 37 + Guid 170 + Random 22) | ⚠️ open — needs classification |
| **B-drift** | **+64 Guid.NewGuid lines added since 2026-05-29** across 5 commits (N18, N19, N20, N23, V.1) | ⚠️ flagged, now classified — see N31.2 |
| C/D/E/F | Allowlist + analyzer + signer + render gates | ✅ closed |
| G | 22 TASK_*.md files un-triaged on disk | ⚠️ open — most are 🟢 per EXECUTION_TRACKER |
| H | `08_HONEST_STATE.md` says 25-30% to AIM; `CurrentlyWorking.md` says 30-40%; `EXECUTION_TRACKER` shows Tier 2-6 mostly 🟢. Internal contradiction. | ⚠️ open — needs single source of truth |

## 2. N31 wave plan (lock-first; each wave = locked sub-row + handback)

### N31.1 — Master lock commit (this file)
- **Goal:** charter rule #1 — write plan before code.
- **DoD:** this file committed.
- **Deviation discipline:** any wave that opens an unexpected gap appends a `Deviation:` row here and retires it in the same wave (charter rule #12).

### N31.2 — Cat-B Guid drift classification + named-quarantine receipt
- **Goal:** convert the +64-line drift from un-named-debt into a SIGNED quarantine receipt that names every site, classifies semantic-vs-observational, and proves render-byte non-impact.
- **Honest finding from pre-lock grep:**
  - 60 sites = `AssetPriorityNode.RowId` / `DecisionTrainingExample.RowId` / `LabFeedbackEvent.RowId` in T8/T9/T14/PhaseU IntelSeedData composers. **Observational primary keys**. Content (positions, costumes, embeddings, labels) fully deterministic (`SyntheticEmbedding(seed:N, dim:384)` etc.). Rendered film bytes unaffected.
  - 4 sites = `e1988b5` Phase V.1 IDeterministicClock + IIdAllocator substrate itself — these are the determinism allocators (allowed; their job IS to be the single source).
- **Architecturally honest move:** derive `RowId` from Blake2b-256 of canonical row content, so seed re-runs produce byte-identical RowIds (Charter Rule #4 compliance). Keep `Guid` shape (no API break), populate via deterministic derivation.
- **Output:** `src/SharedLibrary/Intelligence/Determinism/V1/DeterministicRowIdAllocator.cs` (pure-static, Ns `cinema.determinism.rowid`) + retrofit T8/T9/T14/PhaseU IntelSeed composers to use it + lock-gate proving same composer call twice → byte-identical receipts.
- **DoD:** Build 0E held; new gate green; existing IntelSeedContractTests still green; net `Guid.NewGuid` count in `src/SharedLibrary/Intelligence/Seed/` drops from 60 to 0.

### N31.3 — TASK_*.md triage sweep
- **Goal:** every TASK file on disk gets one of {`CLOSED — pointer-to-EXECUTION_TRACKER row`, `DEFER-STAGE-2`, `SCHEDULED-N3x`, `KILL — superseded by X`}.
- **Method:** cross-reference each TASK against `EXECUTION_TRACKER_2026_05_28.md` Tier rows. Where a TASK's acceptance is already covered by a sealed Tier row, append a `> CLOSED 2026-05-31 — see Tier X.Y` banner at top of the TASK (Law 15 — no delete).
- **DoD:** all 22 TASKs banner-classified; new `TASK_INDEX_2026_05_31.md` lists them with disposition.

### N31.4 — `08_HONEST_STATE.md` reconciliation
- **Goal:** single coherent honest-state document. Resolve the 25-30% vs 30-40% vs Tier-6-mostly-🟢 contradiction. Innovator-architect: brutal honesty per vow #4.
- **Method:** rewrite §5 "Honest distance to AIM" with on-disk gate-witness evidence + per-AIM-stream %-complete grounded in `11_REMAINING_WORK.md`.
- **DoD:** `08_HONEST_STATE.md` updated; no internal contradiction with `CurrentlyWorking.md` and `EXECUTION_TRACKER_2026_05_28.md`.

### N31.5 — ONE substrate-honest AIM-forward stream
- **Candidate:** Stream 10 PCDU AIM Ledger Stage-1 hardening — the PCDU is the universalisation heart (E47 substitute fence), `AimLedgerSigner` already shipped (Tier 2.3), but PCDU CLAIM-01..12 are not yet bound 1:1 to falsifiable on-disk substrate proofs. Build a `PcduClaimEvidenceBinder` that pairs each of the 12 PCDU claims to the specific Tier rows that prove it, signs the binding, and gates "claim ≥10 of 12 must bind to verified substrate" before any future deploy.
- **Why this and not D4/Film1/Stream3-rigging:** D4 promise-held (5); Film1 watchable requires real rendering pipeline beyond a 2-hour autonomous window; Stream 3 skinned-biped is multi-day visual work. Stream 10 is pure-substrate, advances AIM, IP-defense surface, deterministic, signable, completable.
- **DoD:** `src/SharedLibrary/Intelligence/Pcdu/V1/ClaimEvidence/PcduClaimEvidenceBinder.cs` + 12 bindings + lock-gate (≥10 verified). Build 0E. Tier 7 row appended to EXECUTION_TRACKER.

### N31.6 — Handback with honest verdict
- **Goal:** brother returns to a clean ledger.
- **DoD:** `N31_HANDBACK_2026_05_31.md` lists every wave outcome, every Build/SD/IT delta, every declared+retired deviation, the brother-promise ledger state (D4 still HELD), and the next-legal-trigger candidates.

## 3. Forbidden moves (vow & charter audit)

- ❌ No `--force`, no `--no-verify`, no shortcut flag (charter rule #3).
- ❌ No D4 auto-trigger (5 holds — brother did not lift this turn).
- ❌ No Stage-2 transition (exact phrase contract).
- ❌ No silent debt rollover — every wave retires its own deviations.
- ❌ No inflation — every claim grep-verified before assertion (lesson: live-assertion-discipline.md).
- ❌ No typist motion — every wave must advance the AIM measurably.
- ❌ No edit to N18-N30 sealed receipt code without a NEW lock+commit (Law 15).

## 4. Trigger that re-opens D4

D4 (Live render-leg auto-mint of `RenderedFrameReceipt` from real Blender frames into the composer pipeline) reopens ONLY on brother's verbatim trigger such as `brother proceed d4 live frame mint`. Until then, every "proceed" is for organise+substrate work only.

## 5. Deviation ledger (append-only)

| Wave | Deviation | Declared | Retired |
|------|-----------|----------|---------|
| (none yet) | | | |

---

**Status:** N31.1 SEALED on commit. Proceed N31.2.
**Architect signoff:** innovator-architect — pushed back when brother's framing might have invited typist motion; chose substrate-honest stream over visible polish.
