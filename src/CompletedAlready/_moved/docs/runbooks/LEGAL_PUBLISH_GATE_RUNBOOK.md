# LEGAL_PUBLISH_GATE_RUNBOOK — P2.9

**Ns:** `cinema.phase2.legal-gate`
**Schema:** `cinema.legal-publish-gate.manifest.v1`
**Owner:** Bharat Content Pipeline V3

P2.9 closes the per-story PUBLISH-GATE surface — for each of the 13
canonical stories (T01..T13), `LegalPublishGateMatrix` fuses the
P2.8 bundle contract with the P1.14 LegalConsentMatrix into a
signed gate-decision receipt that downstream P2.10..P2.12 stages
MUST verify before any publish.

| Upstream | Source | Hash field |
|---|---|---|
| P2.8 | `StoryOutputBundleMatrix.Plan(storyId)` | `BundleContractHashHex` |
| P1.14 | `LegalConsentMatrix.Rows` | `LegalManifestHashHex` |
| P2.9 derived | required-categories canonical | `RequiredCategoriesHashHex` |

Each upstream hash = first 16 hex chars of Blake2b-256 over the
canonical content string. Same `storyId` → byte-identical plan.

---

## §1 Gate decision rule

For every story:

```
ALL required asset categories present in P1.14 matrix → PASS  (PublishAllowed=true)
ANY required category missing                         → BLOCK (PublishAllowed=false)
```

P2.9 ships with `RequiredAssetCategoriesAllStories =
LegalConsentMatrix.CanonicalCategoryNames` (the full 6-row P1.14
set) for every story. Since P1.14 by construction covers all 6
categories, P2.9 PlanAll yields `PASS` for every story today
(13/13 PASS).

### Per-story decision table (offline charter snapshot)

| Story | Tier | Required Cats | Decision | Allowed |
|---|---|---|---|---|
| T01..T13 | per-P2.3 | 6 (full P1.14 set) | **PASS** | **true** |

---

## §2 Operator workflow

### Offline (charter-only, Vow-11 surface)
1. `LegalPublishGateMatrix.PlanAll()` returns 13 gate plans.
2. `LegalPublishGateManifestReceiptSigner.Sign(...)` signs each.
3. Verify via `Verify(receipt, e, n)`.
4. Downstream P2.10..P2.12 require `PublishAllowed == true` AND
   `Verify(receipt) == true` AND
   `receipt.BundleContractHashHex` matches the
   re-derived P2.8 bundle hash.

### Live (no Live half)
P2.9 is pure-deterministic. No subprocess, no IO. The gate runs
in the same .NET process as the downstream publish step. The
operator-facing license registry (e.g. external takedown signal)
is honestly deferred (see §5 #6).

---

## §3 Smoke probes

- `dotnet test tests/IntegrationTests/IntegrationTests.csproj --filter "FullyQualifiedName~LegalGate"` — pure gate-plan assertions.
- Tamper smoke: change any P2.8 upstream contract content → P2.9
  `BundleContractHashHex` changes → receipt verify fails.
- Tamper smoke: change any P1.14 row → P2.9
  `LegalManifestHashHex` changes → receipt verify fails.

---

## §4 Wiring

**Upstream (consumed by P2.9):**

| Source | Surface |
|---|---|
| P2.8 `StoryOutputBundleMatrix` | per-story bundle plan content hash |
| P1.14 `LegalConsentMatrix` | global clearance row set + hash |

**Downstream (will consume P2.9 manifests):**

| Sink | Surface |
|---|---|
| P2.10 T01-first-done | publish only if `PublishAllowed && Verify` |
| P2.11 all-13-done | per-story gate verify before publish |
| P2.12 phase-2-sealed | acceptance manifest carries 13 gate receipts |

---

## §5 Honest Deferrals (Vow-12)

1. **Per-story category subsetting is NOT P2.9 surface.** Every
   story today requires the full 6-row P1.14 set. A story that
   uses (say) only narrator + CC0 assets still pulls
   `LoraWeights` + `ReferenceFaces` + `TtsVoiceSamples` etc. into
   its gate. Per-story subset = Phase 4+ when the per-shot
   manifest walk lands.
2. **No external legal-register call.** P2.9 trusts the offline
   P1.14 matrix. An external takedown signal cannot revoke a
   signed PASS receipt today — runbook-only workaround is to
   re-sign with the offending category removed from P1.14.
3. **No expiry / TTL on PASS receipts.** Signed receipts are
   timestamped (`GeneratedAtUtcIso`) but downstream stages do
   NOT enforce age. Time-bounded validity = Phase 4+.
4. **No license-conflict detection across rows.** If two P1.14
   rows ever pinned conflicting licenses for the same source,
   the gate would still PASS because the rule is presence-only.
   Conflict detection = future P1.14 lint, not P2.9.
5. **No PII / age-rating gate.** P2.9 covers asset clearance
   only; content-rating is Phase 5+ Grand UX.
6. **No real-time consent revocation.** Talent revoking a
   `Bharat-Talent-Release-v1` would require re-running the
   pipeline; no live revocation channel.
7. **PublishAllowed is advisory at P2.9.** Downstream stages
   are required to verify it, but P2.9 itself does not run the
   publish step. Wiring lands at P2.10+.
8. **HTTP env-flake band (PipelineApiTests etc.) still escapes
   the LiveService filter** — same disclosure as P2.7/P2.8;
   not a P2.9 regression.

---

## §6 Triggers

- **Proceed:** `brother proceed p2.9 legal gate live` (FIRED 2026-05-18)
- **Lock:**    `brother lock p2.9 legal gate live`
- **Parent (Phase 2 sealed):** `brother lock phase 2 cinema first done`

**Charter discipline:** No `--force`, no `--no-verify`, no auto-advance.
