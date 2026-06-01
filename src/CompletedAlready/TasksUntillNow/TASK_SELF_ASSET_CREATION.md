# TASK — Self Asset Creation (in-house, no SaaS in critical path)

| Field | Value |
|---|---|
| AIM ref | [`06_TECH_STACK.md`](../../BharatCinemaOSAIM/06_TECH_STACK.md) + [`16_QUALITY_BUDGET_INNOVATION.md` §7 IP-sovereignty](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md) + [`13_INTERACTIVE_WORLDS_AND_CHARACTERS.md`](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) + Pae/V1 procedural emission already shipped (see [`08_HONEST_STATE.md` §2 Pae](../../BharatCinemaOSAIM/08_HONEST_STATE.md)) |
| Related tasks | [`TASK_CHILD_REPLACEMENT_INHOUSE_ASSETS.md`](./TASK_CHILD_REPLACEMENT_INHOUSE_ASSETS.md) (paper-plan), [`TASK_STREAM_03_PERFORMANCE.md`](./TASK_STREAM_03_PERFORMANCE.md), [`TASK_STREAM_04_ENVIRONMENT.md`](./TASK_STREAM_04_ENVIRONMENT.md), [`TASK_STREAM_06_ACOUSTIC.md`](./TASK_STREAM_06_ACOUSTIC.md), [`TASK_STREAM_10_PCDU_AIM_LEDGER.md`](./TASK_STREAM_10_PCDU_AIM_LEDGER.md) |
| Where | `AssetFactoryService/` (orchestrator), `Pae/V1` (procedural emission — shipped), `Pae/V2` (PCDU content-addressing — to ship), plus the 8 sidecar services per `00_REGISTRY.md` |
| Phase | C (now) through F (Mythogenesis ERSE) |
| % complete | **~40 %** (Pae/V1 procedural emission for humanoid + quadruped + reptile + bird + prop is shipped; everything else is paper or stub) |
| Verdict | **PARTIAL** |

## Brother's challenge addressed

Brother asked: **"where is self asset creations?"** I had this scattered across Child-Replacement + Streams 3/4/6/10. This task makes it **first-class** and frames it positively: self-asset-creation is the **core competence** of Cinema OS, not a defensive replacement for the child.

## The five doctrine principles (locked)

1. **No money infra in critical path.** Charter Law 6 — all asset stages run on brother's RTX 3070 (8 GB) at proxy quality. Cloud only when product is end-to-end ready.
2. **Open-weights only at first.** No paid asset-gen API in Phase 1; voice APIs only evaluated in Phase 2.
3. **Determinism contract.** Every asset is `(seed, prompt-canonical, modelVersion.weightsHash) → blake2b → asset_id`. Same inputs → same asset, forever (Charter Law 4 / Law 11).
4. **One asset, one signed manifest.** Mirrors the YouTube signer pattern — every asset has a `.sig` before render.
5. **Reuse-or-build verdict per service.** Each of the 8 stub services audited and decided.

## What is already shipped (Pae/V1 — keep + celebrate)

Per [`08_HONEST_STATE.md` §2](../../BharatCinemaOSAIM/08_HONEST_STATE.md):

- Archetypes: humanoid / quadruped-mammal / reptile-shell / bird / prop-static (bmesh emitters + shape-key catalogues + proportions).
- Material recipes + material library + material binding + slot binder (Python emitters).
- Scene composition: `SceneSpec`, `SceneInput`, `SceneBlocking`, `SceneComposer`, `SceneSpecPythonEmitter`.
- Asset cache: `IAssetCache` + `InMemoryAssetCache` + `SqlServerAssetCache`.
- Auditors: `PaeContractAuditor`, `ShotBundleAuditor`.
- Composer: `ShotRenderScriptComposer` (3-segment locked-order Python emission with per-segment Blake2b in header).
- Receipts + signers: `PaeContractDeclaration`, `PaeContractReceipt`, `AssetRequest`, `AssetManifest`.

**This is the deterministic chassis. It works. The rest of this task is what sits on top.**

## What is owed — the four asset disciplines

### Discipline 1 — Character & Prop (open-weights 2D-first, 3D second)

| Need | Local engine | Why |
|---|---|---|
| Character + prop image | Flux.1-schnell (4-step) **or** SDXL-Turbo | Fits 8 GB, deterministic with seed |
| Face bake (consistent character) | InstantID + IPAdapter face seed | One Ethan, every shot |
| Layer split / matting | BiRefNet **or** RMBG-2.0 | Free, deterministic |
| Rigging (limited Phase A) | AnimateDiff-Lightning for talking-head only | Avoids full 3D rig in Phase A |

Couples to PCDU claim #2 (procedural humanoid via bmesh + auto-skin) and claim #11 (same `IdentityHash` across 17 nativities).

### Discipline 2 — Environment (procedural, GN-driven)

| Need | Local engine | Why |
|---|---|---|
| Environment plate | Flux + ControlNet-Depth | Same seed → same Madurai temple every shot |
| 2.5D parallax | local OpenCV/FFmpeg compositor | Free, no model |
| Depth map | Depth Anything V2 small | Real-time, fits VRAM |
| 3D wide shots | Blender 5.1 + EEVEE-Next + CC0 environment kits | For pradakshina / causeway / wide cinematic shots |

Couples to PCDU claim #5 (procedural worlds via GN, deterministic from seed).

### Discipline 3 — Motion (Mixamo + Pae/V1 bone curves + rigged biped — Stream 3)

Owed by Stream 3 (Performance/Acting); listed here so the asset-creation map is complete. PCDU claims #3 (phoneme lipsync), #4 (foot-IK + root motion).

### Discipline 4 — Audio (IP-sovereign synthesis + local voice)

| Need | Local engine | Why |
|---|---|---|
| Voice | Coqui XTTS-v2 (open weights, multilingual Telugu/Tamil/English) | Local, deterministic, free |
| BGM | JUCE / SuperCollider / Faust / STK procedural stack (Stream 6) | IP-sovereign per Law 6, PCDU claim #9 |
| Lipsync visemes | viseme map from Stream 3 RPR | PCDU claim #3 |

Couples to PCDU claim #9 (IP-sovereign procedural BGM, **no external API call leaves the machine during render**).

## Acceptance criteria

- Every asset emitted by any of the 4 disciplines carries a signed `AssetManifest` with `(seed, prompt-canonical, modelVersion.weightsHash) → Blake2b → asset_id`.
- Same inputs → **byte-identical** `asset_id` on machines A and B.
- `AssetFactoryService` is the **only** producer; all other services consume from it via the signed manifest (per [`AssetFactoryService/About.md`](../AssetFactoryService/About.md)).
- Network-socket audit during render proves **no external API call** leaves the machine on the critical path (couples to PCDU claim #9 gate).
- Pae/V2 PCDU content-addressing extends Pae/V1 receipts with `Cid` (Content ID) traceable to inputs (couples to Stream 10).

## Falsifying gates

- **Same-seed gate** — seed=42 across machines A and B → identical Blake2b on every emitted asset (Pae/V1 already passes; extend to Disciplines 1, 2, 4).
- **Identity-cross-nativity gate** — Krishna in all 17 nativity cells → identical `CharacterKit.IdentityHash` (PCDU claim #11).
- **No-SaaS gate** — render the full Phase A pipeline with all network interfaces blocked → render must complete; if any module reaches out, the gate fails.
- **Manifest-tamper gate** — flip any byte of any `AssetManifest` field → verify fails.

## The economics (why this matters)

Per [`16_QUALITY_BUDGET_INNOVATION.md` §7](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md): owning the asset stack is **not** just cultural. It is economic. SaaS asset-gen in the critical path produces compounding per-render cost + termination risk + provenance risk. The owned stack is a one-time engineering investment **amortised across every future render of all 221 cells**.

After this task ships, the **marginal asset cost per film approaches zero**.
