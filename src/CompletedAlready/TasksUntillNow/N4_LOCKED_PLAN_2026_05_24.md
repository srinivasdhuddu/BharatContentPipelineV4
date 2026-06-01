# N4 — Privacy-Budgeted Nativity · LOCKED 2026-05-24

> Charter Rule 1: written **before** any N4 code.

Trigger (verbatim): `brother proceed n4 privacy budget nativity`.

Rung N4 of
[PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md](PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md).
AIM source: §7 "Privacy-budgeted nativity adaptation" of
[10_INNOVATIONS_BEYOND_RESEARCH.md](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md):

> Each of the 17 nativity lanes consumes a **cultural-fidelity
> budget** so the system cannot fake nativity beyond the
> data-licence scope it has for that lane. Cultural authenticity is
> treated as a budgeted resource, not an aspiration.
> **Ethics-as-engineering.**

## 0. Goal (one sentence)

Treat per-nativity-lane cultural fidelity as a **signed, accounted
resource**: every lane carries a signed license capping how much
fidelity is licensed, every plan that asserts a lane carries a
signed spend, and a ledger refuses to authorize any spend that
would exceed the license — under a single audit signal
`cinema.nativity.budget|fidelity-violation`.

Domain note: this is distinct from the *analytics* differential
privacy `PrivacyBudgetLedger` already present at
`src/SharedLibrary/Privacy/`. That ledger is for CIL telemetry
( ε,δ accounting). N4 is for **cultural-fidelity licence
accounting per nativity lane** — same surface metaphor ("budget"),
different domain. New namespace `SharedLibrary.Intelligence.Nativity.V1.Budget`
keeps them physically separate.

## 1. Strategy (Law 15 — additive only)

The `NativityLane` enum and every prior consumer (Phase A V6p,
N1..N3) stays untouched. N4 ships purely additively under a new
namespace so any orchestrator may opt into the contract; no
existing call site is forced to change.

Three sealed audit records:

- `CulturalFidelityLicense` — per-lane signed cap (`LicensedFidelityBp`,
  0..10000 basis points).
- `NativityBudgetSpend` — per-plan signed debit, bound to the
  plan-hash and the lane-tag, with a rationale.
- `NativityBudgetLedger` — signed roll-up: lane-tag, license-hash
  it is bound to, list of accepted spend-hashes
  (canonicalized: sorted by spend-hash for replay determinism),
  running total in basis points.

One pure-static gate, one pure-static applier:

- `NativityBudgetGate.Authorize(license, ledger, spend, e, n)` —
  enforces 6 rules; any failure throws
  `cinema.nativity.budget|fidelity-violation`.
- `NativityBudgetLedgerSigner.Append(license, ledger, spend, d, e, n)`
  — calls `Authorize` first, then appends the spend hash, increments
  the total, re-signs the new ledger.

## 2. Sub-steps (sequential, locked)

| # | Sub-step | DoD |
|---|---|---|
| **N4.1** | `CulturalFidelityLicense` sealed record + `CulturalFidelityLicenseSigner` pure-static. SchemaTag `cinema.nativity.license.v1`. Ns `cinema.nativity.license`. Fields: `Schema, NativityLaneTag, LicensedFidelityBp, LicenseHashBlake2b, SignatureHex`. Assemble validates lane via `NativityLaneExtensions.Parse` and rejects `LicensedFidelityBp < 0` or `> 10000`. | sign+verify roundtrip. |
| **N4.2** | `NativityBudgetSpend` sealed record + `NativityBudgetSpendSigner`. SchemaTag `cinema.nativity.budget.spend.v1`. Ns `cinema.nativity.budget.spend`. Fields: `Schema, NativityLaneTag, PlanHashBlake2b, FidelitySpentBp, Rationale, SpendHashBlake2b, SignatureHex`. Assemble validates lane, rejects `FidelitySpentBp <= 0` or `> 10000`, rejects empty `PlanHashBlake2b` or empty `Rationale`. | sign+verify roundtrip. |
| **N4.3** | `NativityBudgetLedger` sealed record + `NativityBudgetLedgerSigner` pure-static. SchemaTag `cinema.nativity.budget.ledger.v1`. Ns `cinema.nativity.budget.ledger`. Fields: `Schema, NativityLaneTag, LicenseHashBlake2b, AcceptedSpendHashesBlake2b (IReadOnlyList<string>, sorted), TotalSpentBp, LedgerHashBlake2b, SignatureHex`. `Empty(license)` returns an empty signed ledger bound to that license. Canonical JSON sorts the spend-hash list. | sign+verify roundtrip; Empty deterministic. |
| **N4.4** | `NativityBudgetGate.Authorize(license, ledger, spend, e, n)` pure-static. Ns `cinema.nativity.budget.gate`. Enforces six rules: (a) license verifies; (b) spend verifies; (c) ledger verifies; (d) `spend.NativityLaneTag == license.NativityLaneTag == ledger.NativityLaneTag`; (e) `ledger.LicenseHashBlake2b == license.LicenseHashBlake2b`; (f) `ledger.TotalSpentBp + spend.FidelitySpentBp <= license.LicensedFidelityBp`. Any failure → throw `cinema.nativity.budget\|fidelity-violation`. Also: idempotency — re-applying a spend already present in `AcceptedSpendHashesBlake2b` is refused (`fidelity-violation`). | refusal reason exact. |
| **N4.5** | `NativityBudgetLedgerSigner.Append(license, ledger, spend, d, e, n)` — calls `Authorize` first, then returns a new ledger with the spend hash inserted (sorted), `TotalSpentBp += spend.FidelitySpentBp`, re-signed. | append idempotent on retry only when same spend collides — actually refused (single-credit accounting). |
| **N4.6** | Lock gate `tests/StackDiscipline/NativityBudgetLockGate.cs`. Env `RUN_N4_LOCK=1`. Ns `n4.nativity.budget.lock`. 12 facts G-N4-1..G-N4-12. | 12/12 green. Combined (9 prior + N4 = 10 env flags) = **305/305** (293 + 12). Full build clean, 0 BCO001 delta. |

## 3. The 12 falsifying facts

1. **G-N4-1** — namespaces + schema tags + env flag pinned (`cinema.nativity.license.v1`, `cinema.nativity.budget.spend.v1`, `cinema.nativity.budget.ledger.v1`; `RUN_N4_LOCK`).
2. **G-N4-2** — `CulturalFidelityLicenseSigner` sign+verify roundtrip under charter triple.
3. **G-N4-3** — `NativityBudgetSpendSigner` sign+verify roundtrip; spend binds plan-hash byte-for-byte.
4. **G-N4-4** — `NativityBudgetLedgerSigner.Empty(license)` is deterministic + signature-verified; `LicenseHashBlake2b == license.LicenseHashBlake2b`; `TotalSpentBp == 0`.
5. **G-N4-5** — Gate REFUSES tampered license (`fidelity-violation`).
6. **G-N4-6** — Gate REFUSES tampered spend (`fidelity-violation`).
7. **G-N4-7** — Gate REFUSES lane-tag mismatch between spend and license (`fidelity-violation`).
8. **G-N4-8** — Gate REFUSES ledger bound to a different license (`fidelity-violation`).
9. **G-N4-9** — Gate REFUSES spend that would exceed license cap (`fidelity-violation`); boundary: `total + spend == cap` is **accepted**; `total + spend == cap + 1` is **refused**.
10. **G-N4-10** — Gate REFUSES double-spend: appending the same signed spend twice throws on the second `Append`.
11. **G-N4-11** — Determinism: same `(license, ledger, spend)` → byte-identical `LedgerHashBlake2b + SignatureHex` after `Append` on replay; canonical sort of `AcceptedSpendHashesBlake2b` independent of insertion order.
12. **G-N4-12** — Charter Rule 13: no `pixel`/`video`/`frame` substrings on any of `CulturalFidelityLicense`, `NativityBudgetSpend`, `NativityBudgetLedger` public surfaces.

## 4. Honest scoping (Law 18)

- **Licence issuance is out-of-band.** N4 enforces accounting given a
  signed license; producing the license (from real licence
  agreements / corpus audits) is a later operational step.
- **Spend amounts are policy.** Choosing what `FidelitySpentBp` to
  charge per plan is policy (likely tied to ENS axes / cultural
  overlay hash) and is not decided here. N4 is the *contract layer*.
- **No CIL ε,δ interaction.** Differential privacy budget for
  telemetry remains the existing `PrivacyBudgetLedger`. They are
  intentionally separate ledgers.
- **No orchestrator wiring yet.** As with N3, this is the contract
  surface; the dispatcher switchover lands in a later rung.

## 5. Charter checklist (verify before commit)

- [ ] Sealed records, primary-ctor only.
- [ ] Pure-static signers + gate + ledger appender.
- [ ] Ns echoed in every reason; single audit signal `fidelity-violation`.
- [ ] Canonical JSON → Blake2b-256 → textbook RSA. Charter triple.
- [ ] Fixed UTC `2026-05-04T12:00:00Z` (no time fields in records here, but fixtures honor).
- [ ] No `--force`, no `--no-verify`.
- [ ] BCO001 baseline preserved (0).
- [ ] No deletion (Law 15).
- [ ] N1 + N2 + N3 + Phase A + Phase U still green.

## 6. Verdict template

```
N4 SHIPPED — Privacy-Budgeted Nativity.
Files:  <links>
Gate:   12/12 G-N4, env RUN_N4_LOCK=1.
Regression: PhaseU 39, PhaseA 12, N1 12, N2 12, N3 12, N4 12 → 305 total.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": license issuance pipeline; per-plan spend-amount
policy; orchestrator switchover.
Next reserved trigger: `brother proceed n5 aad`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N4 — Privacy-Budgeted Nativity
- Substrate folder: `src/SharedLibrary/Intelligence/Nativity/V1/Budget/`
- Lock-gate file: `tests/StackDiscipline/NativityBudgetLockGate.cs`
- Env flag: `RUN_N4_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
