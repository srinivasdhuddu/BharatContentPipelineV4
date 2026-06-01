# TASK_PRIVACY_BUDGET_INTEGRATION — Privacy Budget as a Runtime Type

> **Closes AIM gap V4-G3.** Spec source: [`BharatCinemaOSAIM/07_DISCIPLINE.md`](../../BharatCinemaOSAIM/07_DISCIPLINE.md) §3 — *"Privacy-budget propagation gates whether a cache hit is honoured for sensitive inputs (frozen-scope → returns `NaN + frozen reason`)."* + [`10_INNOVATIONS_BEYOND_RESEARCH.md`](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md) innovation #3.

## Why this exists

The concept is law in 07/10. No task wires `PrivacyBudget` into the reflection layer, the CIL replayable-cache key, or any kernel that handles sensitive inputs. Without this, the No-Illusion contract leaks at the CIL boundary.

## Scope

1. `PrivacyScope` enum — `Open | Restricted | Frozen | Refused`.
2. `PrivacyBudget` sealed record — `MaxSpendPerAxis: IReadOnlyDictionary<EmotionalAxis, double>`, `MaxSpendPerNativity: IReadOnlyDictionary<NativityLane, double>`, `Scope: PrivacyScope`, `SigBlake2B256`.
3. `PrivacyBudgetService` — pure-static. `TryDebit(budget, axis, amount) → (newBudget, scope)`. Idempotent on identical input.
4. **CIL cache integration.** The replayable-inference cache (see [Innovation #3](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md)) extends its key:
   ```
   cache_key = blake2b256( seed
                         ‖ modelVersion.weightsHash
                         ‖ input_canonical_hash
                         ‖ privacy_budget_canonical_hash )
   ```
   On `Frozen` scope: return `NaN + frozen reason` instead of cache hit.
5. Wire-points: [TASK_STREAM_08_REFLECTIVE_POLICY.md](./TASK_STREAM_08_REFLECTIVE_POLICY.md), [TASK_STREAM_10_PCDU_AIM_LEDGER.md](./TASK_STREAM_10_PCDU_AIM_LEDGER.md), [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md) (E50 ACS, E51 CRC).

## Definition of Done

- All types ship as sealed primary-constructor records.
- `Ns = "VL.cog.privacy";` echoed in every `Reason`.
- Cache key formula above implemented in `CilInferenceCache` (or equivalent).
- Frozen-scope path proven by a test that asserts `NaN + frozen reason` is returned and signed.
- Privacy-budget canonical hash rolls into `ProvenanceClaim` per scene.

## Falsifying gates

- **G-P1:** Same seed + same input + same budget → byte-identical cache key.
- **G-P2:** Budget hash mutates → cache miss + signed audit entry.
- **G-P3:** Frozen scope → output is `NaN`, reason field starts with `"frozen:"`, signature still valid.
- **G-P4:** Privacy-budget canonical hash present in every `ProvenanceClaim` emitted during Film#1.

## Phase

C. Trigger phrase: `brother proceed privacy budget`.

## Honesty marker

Until shipped, innovation #3 is a claim with a gap. Status: **not started**.
