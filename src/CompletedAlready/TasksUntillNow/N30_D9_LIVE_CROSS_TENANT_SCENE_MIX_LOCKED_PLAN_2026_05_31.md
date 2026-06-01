# N30 — D9-new: Cross-Tenant Scene-Mix Rejection (Live-Proof)

**Locked** 2026-05-31
**Trigger** "proceed brother" (5th in current delegation window:
N27 + N28 + N29 + N30; same standing mandate "no compromise for
universal cinema os and no hardcoded").
**Prior phase** N29 (`d7c8797`, D7-Live closed, three-tier ladder
proven end-to-end).
**Sister phase** N26 (cross-tenant rejection Live-proof at **frame**
rung). N30 extends the same proof to the **scene** rung.

---

## Why this and not D4 / D6 / D8-new

| Candidate | Type | Substrate honesty under standing mandate |
|---|---|---|
| **D4 composer fidelity bump** | feature work | needs brother's scope-lock (tenant + sample budget + acceptance). Auto-triggering would BREAK 4 prior promise holds (N26.3+N27.4+N28.1+N29.1). **PROMISE HOLD #5.** |
| **D6 `enum:` prefix ergonomics** | polish | not substrate. |
| **D8-new bundle file format** | engineering ergonomic | not substrate. |
| **D9-new cross-tenant scene-mix rejection Live** | substrate symmetry closure | ✓ Closes the last cumulative-attack-surface asymmetry: scene rung currently shows "(auto via chain hex)" for cross-tenant rejection. Frame rung was Live-proven in N26. Symmetry under standing mandate "no compromise" demands the scene rung get the same treatment. |

D9-new wins. It is the only candidate that satisfies "no compromise"
while honoring the D4 promise.

## Falsifiable question

Does `RenderedSceneSigner.Sign(...)`, when handed a list mixing
one real-Blender-rendered T9 shot with one real-Blender-rendered
T14 shot, throw `InvalidOperationException` with axis-cell-mismatch
diagnostic — regardless of which tenant's axis-cell/composer is
supplied as the scene's identity?

## DoD

A single new Live IT (1 fact) that:

1. Renders **one** T9 frame via real Blender 5.1 (1-frame shot A).
2. Renders **one** T14 frame via real Blender 5.1 (1-frame shot B).
3. Signs each as a `RenderedShotReceipt` under its native axis-cell + composer.
4. Asserts both shots' `ContentHashHex` verify under fixture (sanity).
5. **Attack 1** — passes both shots to
   `RenderedSceneSigner.Sign(...)` under `NoirUrbanAxisCell`+T9 composer.
   Expects `InvalidOperationException` containing
   `shot[1]-axis-cell-mismatch`.
6. **Attack 2** — passes both shots to
   `RenderedSceneSigner.Sign(...)` under `SciFiCorridorAxisCell`+T14 composer.
   Expects `InvalidOperationException` containing
   `shot[0]-axis-cell-mismatch`.
7. **Attack 3** — passes two genuine T9 shots (re-using shot A
   twice for byte-economy) under `NoirUrbanAxisCell` + **T14 composer**.
   Expects `InvalidOperationException` containing
   `composer-id-mismatch` (proves the composer-id check fires
   independently of axis check).
8. Persists per-shot receipts + a `forged_attempts.txt` log of
   the three rejection messages to `outputs/T9_T14_cross_tenant_reject/`.

| Wave | Goal | Files | Risk | Status |
|---|---|---|---|---|
| **N30.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed `9afbe2a` |
| **N30.2** | NEW `T9T14CrossTenantSceneMixRejectionLiveTests` (1 Fact, gated). | +1 IT | Medium (TWO real Blender invocations) | 🟢 sealed `248e85f` (Live PASS 5.3s; 1 declared+retired-same-phase deviation) |
| **N30.3** | Handback `src/MyBrotherMemory/N30_HANDBACK_2026_05_31.md`. Update P_CLEAN + plan rows. Route D4 (5th hold) + D6 + D8-new to N31. | +1 doc | Low | 🟢 sealed _this commit_ |

## Substrate edits

**ZERO.** `RenderedSceneSigner.Sign` already throws on axis-cell
mismatch (line 96-99) and composer-id mismatch. This phase only
PROVES the existing throw against real Blender bytes. Pure
exercise of N28 substrate.

## SD delta

**ZERO.** No algebra changes; the inconsistency throws are already
covered in SD via `RenderedSceneSignerContractTests`. The new
fact lives entirely under the `.Live.` namespace and is filtered
out of the standard suite.

## Brother-promise ledger after N30.1

D4 not-auto-triggered HELD across **5** consecutive proceed-triggers
(N26.3 + N27.4 + N28.1 + N29.1 + N30.1). Architect will not auto-trigger
D4 without explicit scope-lock.

## Charter compliance

- Rule #1 (lock-first): this commit.
- Rule #8 (Live gate every phase): N30.2 ships the Live IT.
- Rule #12 (truthful verdict): zero substrate edits, zero SD delta,
  one targeted Live fact.
- Rule #13 (audit-before-draft): verified `RenderedSceneSigner.Sign`
  at lines 90-104 — axis triple check at line 96-99, composer-id
  check follows immediately. Both throw `InvalidOperationException`
  with Ns-prefixed diagnostic strings.
- Vow #8 (innovator-architect): under 5th proceed-trigger without
  scope, picked the ONE remaining substrate-honest move that
  closes a cumulative attack-surface asymmetry without breaking
  the D4 promise.

Status = Green. Stage 1 Development continues without compromise.
