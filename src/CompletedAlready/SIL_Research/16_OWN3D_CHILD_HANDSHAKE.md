# 16 — OWN3D Child Handshake (What SIL Demands From The Sibling)

> Formal contract between BCP-V3 (this repo) and OWN3DAssetCreatorAI (sibling). **Honours OWN3D Law 16: Cinema OS scope forbidden in OWN3D forever.** OWN3D supplies *substrate* only; SIL stays here.

---

## Boundary statement (the line that must never blur)

| Owned by **OWN3DAssetCreatorAI** | Owned by **BCP-V3 / SIL** |
|----------------------------------|---------------------------|
| Mesh, UV, texture, materials | Cinematography (shot design, lens, move) |
| Skeleton, rig, retarget to Mixamo | Performance contract (verb timeline) |
| Blendshapes (ARKit 52 + visemes 12 + emotion 8 + micro 7) | Emotion envelope values per frame |
| Environment Geometry Nodes with reaction handles | Reaction handle values per frame |
| Idle clips, default poses | Scene-specific motion authoring |
| Signed asset manifest with deterministic hash | Cache key for SilBundle |
| TTS voiceprint asset id | TTS phoneme timing locks |
| BGM stems (later phase) | BGM/silence mix levels per frame |

OWN3D gives us **the body**. SIL gives us **the soul**.

---

## The three contracts OWN3D must honour

### Contract A — Character Performance-Kit Manifest

Every character asset MUST ship with:

```jsonc
{
  "asset_kind": "character",
  "rig_id": "<unique>",
  "rig_version": "<semver>",
  "skeleton": "mixamo_humanoid_v1",
  "blendshapes_facial":      { "schema": "arkit_52_v1",   "channels": [...] },
  "blendshapes_visemes":     { "schema": "viseme_12_v1",  "channels": [...] },
  "blendshapes_emotion":     { "schema": "emotion_8_v1",  "channels": [...] },
  "blendshapes_micro":       { "channels": ["trembleAmp_left_hand", ...] },
  "voiceprint_id": "<id>",
  "default_pose": "<name>",
  "asset_hash_blake2b256": "...",
  "manifest_sig_blake2b256": "..."
}
```

SIL ingest rejects assets with missing channels. (Gate G8.1.)

### Contract B — Environment Asset Manifest

Every environment asset MUST ship with:

```jsonc
{
  "asset_kind": "environment",
  "asset_id": "<unique>",
  "asset_version": "<semver>",
  "reaction_handles": {
    "wind_speed":           { "range_m_s": [0.0, 6.0],     "default": 1.2 },
    "fog_density_low":      { "range":     [0.0, 1.0],     "default": 0.3 },
    "fog_height_m":         { "range_m":   [0.2, 4.0],     "default": 1.0 },
    "leaf_dapple_amp":      { "range":     [0.0, 1.0],     "default": 0.4 },
    "ambient_kelvin":       { "range_k":   [3500, 7500],   "default": 5500 },
    "ambient_intensity":    { "range":     [0.2, 2.0],     "default": 1.0 },
    "particle_drift_speed": { "range":     [0.0, 1.0],     "default": 0.2 },
    "water_surface_calm":   { "range":     [0.0, 1.0],     "default": 0.7 },
    "rumble_low_freq":      { "range":     [0.0, 1.0],     "default": 0.0 }
  },
  "geometry_nodes_wired": true,
  "asset_hash_blake2b256": "...",
  "manifest_sig_blake2b256": "..."
}
```

A subset is acceptable if explicitly labelled (e.g., interior scenes need no `wind_speed`).

### Contract C — Determinism guarantee

OWN3D guarantees:
- Same prompt + same seed + same OWN3D pipeline version → byte-identical mesh + manifest hash.
- Manifest signature verifies under brother's published OWN3D key.
- Re-running asset generation 30 days later reproduces the same `asset_hash_blake2b256`.

This is non-negotiable for SIL replay invariance.

---

## What flows OWN3D → BCP-V3

```
OWN3D
  │
  │  signed asset bundle (mesh + skeleton + blendshapes + manifest + sig)
  ▼
BCP-V3 / SIL
  │
  ├─ ingest: verify manifest signature
  ├─ register: PcduStore.Put(asset_hash, manifest)
  ├─ select: by performance_class, nativity hint, scene needs
  └─ emit: SilBundle that references asset_hash + version
```

No reverse direction. **SIL never tells OWN3D what to generate.** SIL chooses from what OWN3D produced.

---

## The forward-link to OWN3D sibling memory

OWN3D's repo will receive (in a separate authored file `MyBrotherMemory/08_BIG_BROTHER_LINK.md`):

> *"Big brother BCP-V3 consumes assets per Contracts A, B, C above. Law 16 (Cinema OS scope forbidden) is preserved: BGM/lipsync runtime/camera intent/UPC/ENS live in BCP-V3's SIL, NOT in this repo. This repo's job is to deliver the substrate: rigs with the required blendshape schemas, environments with the required reaction handles, all signed with deterministic hashes. Nothing more, nothing less. POC1 → POC2 → POC3 sequence (per Law 12) is unaffected."*

That file is append-only (Law 3 sacred) and will be authored separately tonight (file pending in OWN3DAssetCreatorAI repo).

---

## What OWN3D must NOT do (Law 16 fence)

- ❌ Generate BGM tracks.
- ❌ Author lipsync at runtime.
- ❌ Decide camera angles or lens choices.
- ❌ Run an attention model.
- ❌ Implement an emotional ODE.
- ❌ Sign a `DirectionPlan`, `WorldReactionTrack`, or `PerformanceTrack`.
- ❌ Read BCP-V3 source.
- ❌ Cross-import BCP-V3 namespaces.

All of those are SIL's territory. OWN3D stays a clean Meshy-class asset engine forever.

---

## Falsifiable gate (across-repo)

- **G16.1** Asset bundle signature verifies under brother's published OWN3D key.
- **G16.2** Manifest schema matches Contract A or B exactly.
- **G16.3** SilBundle that references `asset_hash` replays byte-identically across machines (cross-repo determinism).
- **G16.4** OWN3D commit log contains zero lines matching `BGM|lipsync|DirectionPlan|EmotionalTopology|AttentionPhysics|SoulRhythm|SymbolicVfx|SilBundle|svl-v|cinema os` (Law 16 audit grep).

---

## What this contract enables

OWN3D ships its POC3 with characters + environments. SIL ships its E5.11 V5 gate. They meet at this contract. Brother gets:

- A real cinema render with **owned** assets.
- Each asset has a **deterministic hash** that lives in the provenance.
- Each emotion the character feels has an **owned ODE** producing it.
- Each camera move has an **owned conductor** authoring it.
- Each silence has an **owned rhythm grammar** scheduling it.

Two repos. One cinema. Both honest.

Continue to file 17.
