# N3 — Counterfactual Plan Contract · LOCKED 2026-05-24

> Charter Rule 1: written **before** any N3 code.

Trigger (verbatim): `brother proceed n3 counterfactual contract`.

Rung N3 of
[PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md](PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md).
AIM source: §6 "Counterfactual cinema on every plan" of
[10_INNOVATIONS_BEYOND_RESEARCH.md](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md):

> Every `PerformancePlan` carries one **signed counterfactual
> branch** — "what if emotion were X instead". **This is a contract
> field, not an optional debugging feature.**

## 0. Goal (one sentence)

Upgrade `CounterfactualRenderReceipt` from a *sibling* receipt
(Phase A V6p) to a **hard contract binding** on the plan, so that
no `UpcPerformancePlanReceipt` can pass downstream without a
co-signed counterfactual that is (a) signature-verified,
(b) bound to that exact plan hash, (c) provably distinct from
chosen.

## 1. Strategy (Law 15 — additive only)

The existing `UpcPerformancePlanReceipt` is consumed by Phase A
runner / consumer / saga. Mutating its positional fields would
break every Phase A test and the V6p chain.

Therefore N3 ships **additively**:

- **NEW** `BoundPerformancePlan` sealed record + signer that wraps
  `(SignedPlan, SignedCounterfactual)` into one canonical bound
  audit record. The bound record is the *contract*: downstream
  must accept the bound form, not the bare plan.
- **NEW** `BoundPerformancePlanGate` pure-static validator that
  refuses any (plan, counterfactual) tuple that violates the
  contract, with single audit reason
  `cinema.upc.plan.counterfactual|contract-violation`.
- Phase A's existing `PerformancePlanConsumerService.Consume(plan)`
  remains untouched (V6p still green). N3 adds a sibling overload
  `ConsumeBound(BoundPerformancePlan, …)` for code paths that
  adopt the contract going forward.

## 2. Sub-steps (sequential, locked)

| # | Sub-step | DoD |
|---|---|---|
| **N3.1** | `BoundPerformancePlan` sealed record. Fields: `Schema, PlanHashBlake2b, CounterfactualHashBlake2b, BindingHashBlake2b, SignatureHex`. SchemaTag `cinema.upc.plan.counterfactual.v1`. | record compiles. |
| **N3.2** | `BoundPerformancePlanSigner` pure-static. Ns `cinema.upc.plan.counterfactual`. `Bind(signedPlan, signedCounterfactual)` validates+assembles. Standard NES `Sign/Verify`. Canonical JSON strips `BindingHashBlake2b + SignatureHex`. | sign+verify roundtrip. |
| **N3.3** | `BoundPerformancePlanGate` pure-static validator. `Validate(plan, cf, eExp, n)` enforces five rules: (a) plan signature valid; (b) cf signature valid; (c) `cf.ChosenPlanHashBlake2b == plan.PlanHashBlake2b`; (d) `cf.CounterfactualPlanHashBlake2b != plan.PlanHashBlake2b`; (e) cf rationale non-empty. Any failure → throw `cinema.upc.plan.counterfactual\|contract-violation`. | refusal reason exact. |
| **N3.4** | `PerformancePlanConsumerService.ConsumeBound(BoundPerformancePlan, d, e, n)` overload — additive, V6p `Consume(plan)` untouched. Verifies bound record, re-validates contract, then projects to dispatch via existing path. | dispatch hashes round-trip. |
| **N3.5** | Lock gate `tests/StackDiscipline/CounterfactualContractLockGate.cs`. Env `RUN_N3_LOCK=1`. Ns `n3.counterfactual.lock`. 12 facts G-N3-1..G-N3-12. | 12/12 green. Combined (8 prior + N3 = 9 env flags) = **293/293** (281 + 12). Full build clean, 0 BCO001 delta. |

## 3. The 12 falsifying facts

1. **G-N3-1** — namespaces + schema tag + env flag pinned.
2. **G-N3-2** — `BoundPerformancePlanSigner.Bind` + Sign + Verify roundtrip green under charter triple.
3. **G-N3-3** — Bound binds plan hash byte-for-byte (`BoundPerformancePlan.PlanHashBlake2b == plan.PlanHashBlake2b`).
4. **G-N3-4** — Bound binds counterfactual hash byte-for-byte.
5. **G-N3-5** — Gate REFUSES when plan signature invalid (`contract-violation`).
6. **G-N3-6** — Gate REFUSES when counterfactual signature invalid (`contract-violation`).
7. **G-N3-7** — Gate REFUSES when `cf.ChosenPlanHashBlake2b != plan.PlanHashBlake2b` (`contract-violation`).
8. **G-N3-8** — Gate REFUSES when counterfactual is bound to *itself* (`cf.CounterfactualPlanHashBlake2b == plan.PlanHashBlake2b`).
9. **G-N3-9** — Determinism: same `(plan, cf)` → byte-identical `BindingHashBlake2b + SignatureHex` on replay.
10. **G-N3-10** — Tampering bound record's `PlanHashBlake2b` breaks `Verify`.
11. **G-N3-11** — `ConsumeBound` end-to-end: dispatch's `SourcePlanHashBlake2b == plan.PlanHashBlake2b`; AND if bound→cf mismatch is forced by reflection-style swap, ConsumeBound throws `contract-violation`.
12. **G-N3-12** — Charter Rule 13: `BoundPerformancePlan` public surface contains no `pixel`/`video`/`frame` substrings (audit record stays hash-only).

## 4. Honest scoping (Law 18)

- **Counterfactual still has no pixels.** It binds two plan hashes
  + a rationale + score. No "second render" is performed. (This is
  AIM Law 1 "no illusion" — only the chosen leg renders.)
- **V6p Phase A surface unchanged.** `Consume(plan)` overload
  still exists and still green. The contract is *opt-in additive*
  at the call site. Later rungs will switch orchestrator to the
  bound path.
- **CIL `VL.cog.cil.*` counterfactual reason-trace** (the other
  §6 reading) belongs to N10 (Antaranga) and later, not N3.

## 5. Charter checklist (verify before commit)

- [ ] Sealed records, primary-ctor only.
- [ ] Pure-static signer + gate.
- [ ] Ns echoed in every reason.
- [ ] Canonical JSON → Blake2b-256 → textbook RSA. Charter triple.
- [ ] Fixed UTC `2026-05-04T12:00:00Z`.
- [ ] No `--force`, no `--no-verify`.
- [ ] BCO001 baseline preserved (0).
- [ ] No deletion (Law 15).
- [ ] N1 + N2 + Phase A + Phase U still green.

## 6. Verdict template

```
N3 SHIPPED — Counterfactual Plan Contract.
Files:  <links>
Gate:   12/12 G-N3, env RUN_N3_LOCK=1.
Regression: PhaseU 39, PhaseA 12, N1 12, N2 12, N3 12 → 293 total.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": orchestrator switchover to bound path (later);
CIL counterfactual reason-trace (N10+).
Next reserved trigger: `brother proceed n4 privacy budget nativity`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N3 — Counterfactual Plan Contract
- Substrate folder: `src/SharedLibrary/Intelligence/Upc/V1/Contract/`
- Lock-gate file: `tests/StackDiscipline/CounterfactualContractLockGate.cs`
- Env flag: `RUN_N3_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
