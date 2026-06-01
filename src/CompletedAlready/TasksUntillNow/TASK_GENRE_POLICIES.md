# TASK — Genre Policies · 12 per-genre sampling policies on the Bhāva-Kshetra manifold

| Field | Value |
|---|---|
| Source | [`../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md) §4 (Deferred items) — *"Genre Policy authoring — the 12 genre-specific sampling policies that traverse Bhāva-Kshetra ... are authored by Sreeni in a follow-up task file `src/MyBrotherMemory/TASK_GENRE_POLICIES.md`"* |
| Created | 2026-05-23 night (V6n audit) — file was explicitly named in BRF plan but never created |
| Phase | **BRF-prep** — input to Phase 26 onwards (sampling) and Phase 32 gate |
| % complete | **0 %** — not started; brother-authored content pending |
| Trigger phrase | *to be set by brother* |
| Env flag | `RUN_GENRE_POLICIES_LOCK=1` |

## Goal

Twelve **brother-signed** genre policies that tell the BRF traversal
kernel which regions of the Bhāva-Kshetra manifold each genre samples
from, with what density, and under what rasa biases.

## Why this exists

The BRF lock plan explicitly scopes genre-policy authoring out of the
kernel: the kernel *consumes* policies; the policies are brother-signed
input. This file is the engineering register for the input artefact.

## Primitives

- `sealed record GenrePolicy(GenreId, IReadOnlyDictionary<RasaAxis,
  double> RasaBiases, IReadOnlyList<TerrainArchetypeId>
  PreferredArchetypes, IReadOnlyList<TerrainArchetypeId>
  ForbiddenArchetypes, double ThetaLeaveCeiling, byte[] Signature)`.
- 12 entries one per genre (Mythology, Devotional, Moral, Historical,
  Biography, Educational, Romance, Comedy, Thriller, Adventure,
  Fantasy, SciFi) — exactly matching the 12 genres in
  [`14_TAXONOMY_9_DIALS.md`](../../BharatCinemaOSAIM/14_TAXONOMY_9_DIALS.md)
  Dial 1.
- Stored at `src/MyBrotherMemory/genre-policies-v0/policies.json` —
  brother-signed canonical JSON, Charter RSA triple.
- Example bias (from BRF plan): Mythology biases toward
  `{sringara, bhakti, raudra, adbhuta}`; Thriller toward
  `{bhayanaka, raudra}` with high θ_leave.

## Definition of Done

- All 12 policies authored + signed.
- `GenrePolicyRegistry` reads + verifies on every BRF traversal.
- Tampered file → signed refusal at kernel entry.

## Falsifying gates

1. Policy file deserialises and verifies under fixture key.
2. Tampered policy file → refusal.
3. Each policy's `RasaBiases` L1-normalises to 1.0 ± 1e-6.
4. Each policy's preferred-vs-forbidden archetype sets are disjoint.
5. Every Phase-26 `TerrainArchetypeId` appears in at least one policy's
   preferred list (no orphan archetypes).
6. Σ ≤ 24 archetypes serve all 12 genres jointly (BRF Phase 26 invariant
   re-verified at the policy layer).

## Dependencies

- BRF Phase 26 — `TerrainArchetypeId` enum must be closed at 24 first.
- Brother — must author the 12 policy rows (engineering cannot author
  these unilaterally).

## Phase ordering

Held until BRF Phase 26 ships. Charter Rule 1: brother authors, agent
codifies.
