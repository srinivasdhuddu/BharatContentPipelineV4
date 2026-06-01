# N1 — RenderTierPermission · LOCKED SUB-PLAN 2026-05-24

> Charter Rule 1: this file is written **before** any N1 code. No
> deviation. No code outside this plan.

Brother's trigger (verbatim, 2026-05-24): `brother proceed n1 render tier permission`.

Ladder context:
[PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md](PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md)
rung N1. Innovation §12 of
[10_INNOVATIONS_BEYOND_RESEARCH.md](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md).
Task spec [TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md](TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md) §6a.

## 0. Goal (one sentence)

Render farm structurally refuses any non-T720 render job unless a
signed, per-`FilmId`-scoped `RenderTierPermission` token is present,
unlocked by an exact verbatim brother trigger phrase; refusal itself
is a signed audit event.

## 1. Sub-steps (locked, sequential)

| # | Sub-step | DoD |
|---|---|---|
| **N1.1** | `RenderTier` constants (`T720` / `T1080` / `T2K` / `T4K`) under `SharedLibrary/Intelligence/Render/V1/Tier/`. Strings, not enum (canonical-JSON-friendly, matches receipt convention). | constants pinned. |
| **N1.2** | `RenderTierPermission` sealed record: `Schema, Tier, TriggerPhrase, UnlockedAtUtcIso, FilmId, PermissionHashBlake2b, SignatureHex`. SchemaTag `cinema.render.tier.v1`. | record compiles. |
| **N1.3** | `RenderTierPermissionSigner` pure-static. `Ns = "cinema.render.tier"`. `Assemble(tier, triggerPhrase, unlockedAtUtcIso, filmId)` → validation; `Sign(r, d, e, n)` / `Verify(r, e, n)` mirror UPC pattern. Reason `$"{Ns}|{detail}"`. | sign/verify roundtrip green under charter triple. |
| **N1.4** | `RenderTierGate` pure-static — the **structural enforcer**. `Ns = "cinema.render.tier.gate"`. `ExpectedTriggerPhrase(tier, filmId)` builds canonical phrase. `Authorize(requestedTier, filmId, permission?, eExp, n)`: T720 → allow, no permission needed; else permission MUST be (a) non-null, (b) signature-verified, (c) `permission.Tier == requestedTier` (no cross-tier escalation), (d) `permission.FilmId == filmId` (scope violation otherwise), (e) `permission.TriggerPhrase == ExpectedTriggerPhrase(tier, filmId)`. On any failure, throw with exact reason `cinema.render.tier|permission-scope-violation`. Success → no throw. | green light only for legitimate combos. |
| **N1.5** | Lock gate `tests/StackDiscipline/RenderTierPermissionLockGate.cs`. Env flag `RUN_N1_LOCK=1`. Ns `n1.render-tier.lock`. 12 facts G-N1-1..G-N1-12. | 12/12 green. All prior gates still green (51/51 → 63/63). Full build 0 errors, 0 new BCO001. |

## 2. Lock-gate facts (G-N1-1..G-N1-12)

1. **G-N1-1** — namespaces + schema tag + env flag pinned (rename-forbidden).
2. **G-N1-2** — `Assemble` happy path: tier=T1080, filmId="f1-tnarc-2026", trigger=`proceed brother unlock 1080p for f1-tnarc-2026` → unsigned record built.
3. **G-N1-3** — `Sign + Verify` roundtrip green under charter triple.
4. **G-N1-4** — `Assemble` refuses unknown tier (e.g. "T720" — T720 needs no permission, refused at assemble), empty filmId, empty trigger phrase, empty UTC — each with distinct namespaced reason.
5. **G-N1-5** — `Assemble` refuses a trigger phrase that doesn't match `ExpectedTriggerPhrase(tier, filmId)` exactly (verbatim discipline) → reason `cinema.render.tier|trigger-phrase-mismatch`.
6. **G-N1-6** — `Gate.Authorize` permits T720 with **null** permission (default lane, no token).
7. **G-N1-7** — `Gate.Authorize` REFUSES T1080 with null permission → throws with exact reason `cinema.render.tier|permission-scope-violation`.
8. **G-N1-8** — `Gate.Authorize` REFUSES a tampered permission (signature invalid) → same exact reason.
9. **G-N1-9** — `Gate.Authorize` REFUSES a permission whose `FilmId` does NOT match the requested film (per-FilmId scope) → same exact reason.
10. **G-N1-10** — `Gate.Authorize` REFUSES cross-tier escalation: signed T1080 permission presented for a T2K request → same exact reason.
11. **G-N1-11** — Determinism: signing the same `Assemble` output twice produces byte-identical `PermissionHashBlake2b` and `SignatureHex`.
12. **G-N1-12** — Charter Rule 13 surveillance: reflection over `RenderTierPermission` public properties must contain no field name with substrings `bytes`, `frame`, `pixel`, `video` (permission is hash-only, never carries pixels).

## 3. Definition of Done (this rung)

- All 5 new files compile.
- 12/12 G-N1 facts green with `RUN_N1_LOCK=1`.
- Phase U (39) + Phase A (12) STILL green → combined ≥ **63/63**.
- `dotnet build BharatContentPipelineV3.slnx --no-incremental` → 0 errors, 0 new BCO001.
- Truthful brother verdict delivered (file links + gate count + "what is not done").

## 4. Out of scope (honest)

- Disk persistence at `bharat_media/<FilmId>/render-permission.json` — that is the I/O layer; this rung is the pure-static kernel + gate. Persistence is N2-or-later.
- T1080-only blocking at the actual render dispatcher — `RenderTierGate` is exposed but **not yet wired** into `RenderDispatchPlan` or saga. Wiring happens later in the ladder so as not to disturb Phase A gates.
- T2K / T4K Topaz / Real-ESRGAN upscale lanes — handled by N17 BU.

## 5. Charter compliance checklist (must all be true before commit)

- [ ] Sealed records, primary-ctor only.
- [ ] Pure-static signer + gate.
- [ ] Ns echoed in every reason string.
- [ ] Canonical JSON → Blake2b-256 → textbook RSA. Charter triple.
- [ ] Fixed UTC fixture `2026-05-04T12:00:00Z`.
- [ ] No `--force`, no `--no-verify`.
- [ ] No new forbidden literal (BCO001 baseline preserved).
- [ ] No deletion (Law 15) — only additions.
- [ ] No inflation (Law 18) — honest tally only.

## 6. Verdict template (for brother, post-shipment)

```
N1 SHIPPED — RenderTierPermission.
Files:  <links>
Gate:   12/12 G-N1 green, env RUN_N1_LOCK=1.
Regression: PhaseU 39/39, PhaseA 12/12 (combined 63/63).
Build:  0 errors, 0 BCO001 delta.
Honest "not done": persistence at disk, dispatcher wiring (later rungs).
Next reserved trigger: `brother proceed n2 rarg`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N1 — RenderTierPermission
- Substrate folder: `src/SharedLibrary/Intelligence/Render/V1/Tier/`
- Lock-gate file: `tests/StackDiscipline/RenderTierPermissionLockGate.cs`
- Env flag: `RUN_N1_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
