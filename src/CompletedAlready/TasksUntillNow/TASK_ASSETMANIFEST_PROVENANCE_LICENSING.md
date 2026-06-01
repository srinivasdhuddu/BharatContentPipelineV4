# TASK — AssetManifest · Per-stage Seed Provenance + Licensing Chain

| Field | Value |
|---|---|
| Source | `CompletedAlready/ParentChildAllign/002_SALVAGE_DIFF.md` (child salvage fragments S-1 + S-2, approved for parent absorption) |
| Where | `SharedLibrary.Pae.V1.AssetManifest` (Contract A character) + `Contract B environment` schemas — **non-breaking additive** |
| Phase | C (couples to Pae/V1 already-shipped, ahead of Pae/V2 PCDU content-addressing) |
| % complete | **0 %** (Pae/V1 has single `seed` + `pipeline_version`; per-stage and licensing-chain not present) |
| Verdict | **NOT ACHIEVED** |
| Charter laws touched | Law 15 (Reproducibility Vault), Law 18 (Cost / IP Guardian) |

## 1. Why this exists

Pae/V1 already signs `AssetManifest` with a single `seed` field and one `pipeline_version`. That is enough for hash determinism. It is **not** enough for:

- **Stage-by-stage reproducibility 30 days later** — if the image-gen pipeline changed but the rig pipeline did not, today's manifest cannot tell us which stage drifted.
- **Commercial-use verification** — the substrate passes through multiple upstream-licensed components (Hunyuan, SDXL, UniRig, Mixamo, Azure). A signed manifest that says nothing about these chains makes downstream commercial-use audit impossible.

Both are pure **substrate packaging concerns** (no Cinema OS scope). Both are additive (existing verifiers ignore unknown fields).

## 2. Fragment S-1 — `provenance` block (Law 15 packaging)

Non-breaking addition to Contract A + Contract B manifest schemas:

```jsonc
"provenance": {
  "image_seed":       "P06_image2_<UTC>",
  "shape_seed":       "P02_hunyuan_<UTC>",
  "paint_seed":       "P03_hf_paint_<UTC>",
  "rig_seed":         "P04_unirig_<UTC>",
  "pipeline_git_sha": "<git sha of substrate HEAD at forge time>"
}
```

Records **per-pipeline-stage seeds** so a 30-day-later re-run can verify stage-by-stage reproducibility — not just final hash equality.

## 3. Fragment S-2 — `licensing_chain` array (Law 18 + Law 15 hybrid)

Non-breaking addition to Contract A + Contract B manifest schemas:

```jsonc
"licensing_chain": [
  { "stage": "image",   "model": "sdxl-turbo",          "license": "CreativeML-OpenRAIL-M",
    "commercial_use": "conditional", "notes": "restricted-uses clause applies" },
  { "stage": "shape",   "model": "Hunyuan3D-Shape-2.1", "license": "Apache-2.0",
    "commercial_use": "allowed" },
  { "stage": "paint",   "model": "Hunyuan-Paint",       "license": "<TBD-per-weights>",
    "commercial_use": "<TBD>" },
  { "stage": "rig",     "model": "UniRig",              "license": "<TBD>",
    "commercial_use": "<TBD>" },
  { "stage": "retarget","model": "Mixamo",              "license": "Adobe-royalty-free",
    "commercial_use": "allowed-with-restrictions" }
],
"licensing_chain_min_grant": "<reduced grant string computed at forge time>"
```

`licensing_chain_min_grant` is the **reduced minimum grant** across the chain — the most-restrictive clause that survives composition. Downstream consumers check this single string before any commercial use.

## 4. Reference-render sibling artefact (Q1 from `006_BEAUTY_VISION_AND_CLOUD_GPU_PLAN.md`)

Each `AssetManifest` carries a **reference-render PNG** (EEVEE-Next verification frame). Boundary rule:

- The PNG is listed in `asset_files[]` with its own `sha256`.
- The PNG is **NOT** included in `asset_hash_blake2b256` (the signed identity hash).
- Render-quality upgrades (1080p → 4K, EEVEE → Cycles one-off hero) do **not** break asset identity.
- A new field `reference_render: { resolution: "1080p" | "4K", engine: "eevee_next" | "cycles" }` declares what the sibling PNG is. Additive only.

**Child reference render ≠ cinema frame.** The reference PNG is identity verification ("does this rig look like Krishna at rest pose"). The cinema frame is rendered by SIL on the parent side and is governed by [`TASK_FILM1_WATCHABLE_OUTPUT.md`](./TASK_FILM1_WATCHABLE_OUTPUT.md). The two surfaces never compete.

## 5. Acceptance criteria

- `AssetManifest` sealed record extended with three additive fields: `Provenance`, `LicensingChain`, `ReferenceRender` (all nullable for backward compat).
- Each field carries its own canonical-JSON form; manifests that omit them hash identically to today's manifests for those bytes (additive = backward compat).
- A `LicensingChainResolver.ComputeMinGrant(IReadOnlyList<LicensingStage>) → string` pure-static + deterministic + signed into the manifest.
- A `ProvenanceReplayer.Verify(AssetManifest, IReadOnlyDictionary<string, byte[]>) → ReplayVerdict` rebuilds stage outputs from per-stage seeds and confirms each stage hash.
- Reason-trace namespaces: `pae.v1.provenance`, `pae.v1.licensing`, `pae.v1.reference_render`.

## 6. Falsifying gates

- **Stage-replay gate** — flip one byte of the `image_seed` payload while keeping `shape_seed`/`paint_seed`/`rig_seed` intact → `ProvenanceReplayer.Verify` fails on the image stage only, passes the others.
- **Licensing-min-grant gate** — synthesise a chain where one stage is `CC-BY-NC` → `licensing_chain_min_grant` resolves to a non-commercial reduction; commercial-use guard refuses the render with a signed refusal record.
- **Backward-compat gate** — load a pre-this-task manifest (no `provenance`/`licensing_chain`/`reference_render` fields) → verifier accepts; canonical hash matches the historical value byte-for-byte.
- **Sibling-isolation gate** — swap the reference-render PNG bytes for the same asset → `asset_files[].sha256` changes but `asset_hash_blake2b256` does **not** change → signed verifier still accepts. Asset identity is stable across render-quality upgrades.

## 7. Cost (paper estimate)

Two new functions (one per field) on the manifest writer + three sealed-record extensions + four gate tests. **~0.5 day** engineering. The value is in the contract clarity, not the volume.

## 8. Why this matters (the economics, per [`TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md` §7](./TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md))

A signed manifest that does not record licensing chain is a **compounding IP-audit liability**. Owning the asset stack means owning its provenance — including the upstream license graph. This task closes that gap with a half-day of work and zero runtime cost.
