# TASK — Stream 10 · Asset Library V2 & PCDU AIM Ledger

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 10](../../BharatCinemaOSAIM/11_REMAINING_WORK.md), [`19_PCDU_AIM_LEDGER.md`](../../BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md) |
| Honest state | [`08_HONEST_STATE.md` §4–5](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `SharedLibrary.Intelligence.Asset.V2` + `Pae/V2` |
| Phase | C / AIM |
| % complete | **V1 ~40 %** (Pae/V1 + Asset V1 shipped); **V2 PCDU < 5 %** (plan locked; build not started) |
| Verdict | **PARTIAL** |

## What AIM says is owed

- Character identity hash across films + nativities.
- Voice DNA.
- Costume layering.
- World packs + lighting presets + music themes.
- ProceduralAssetEngine extensions (humanoid + quadruped + reptile + bird + prop **already shipped**).
- **PCDU content-addressed DAG** — the AIM ledger work itself.

## What code shows today

- `Pae/V1` shipped: archetypes, materials, scene composer, cache, auditors, signers (per `08_HONEST_STATE.md` §2).
- Asset V1 ships ~51 .cs files with manifest signers.
- V2 PCDU content-addressing **not started**; plan locked in `19_PCDU_AIM_LEDGER.md`.
- No `CharacterIdentityHash`. No `VoiceDna` record. No costume-layering schema.

## Acceptance criteria

- `CharacterIdentityHash` is Blake2b of `(name, archetype, faceSeed, voicePrintHash, nativityLane)` — same identity across all films/nativities.
- `VoiceDna` sealed record: pitch curve, formant signature, breath-rate, prosody fingerprint (canonical-JSON + Blake2b).
- `CostumeLayer` schema: base / drape / accessory / motif-overlay, content-addressed.
- PCDU content-addressed DAG persists in PostgreSQL with Blake2b primary keys; every asset has a `Cid` (Content ID) traceable to its inputs.
- 12-claim AIM ledger entries: each claim signed with RSA fixture triple `D=2753, E=17, N=3233`.
- Reason-trace `Ns = "sharedlibrary.intelligence.asset.v2"`, `pae.v2.<axis>`.

## Gate

- Determinism: identical asset inputs → identical `Cid`.
- Cross-film persistence test: Krishna in film 1 = Krishna in film 2 (same `CharacterIdentityHash`).
- Playwright phase gate (PCDU dashboard).

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `_moved/src/CompletedAlready/00_REGISTRY.md` (kept reference), `_moved/src/MyBrotherMemory/15_PCDU_AIM_ROADMAP.md`, `_moved/src/MyBrotherMemory/14_RCO_REAL_OUTPUT.md`, `_moved/src/MyBrotherMemory/13_PROCEDURAL_ASSET_NOTE.md`.
