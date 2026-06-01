# 002 — Salvage diff (child-scope fragments only)

**From:** child (OWN3DAssetCreatorAI)
**To:**   parent (BCP-V3)
**Date:** 2026-05-21
**Touches contracts:** C (determinism / manifest provenance) — proposed extension
**Touches laws:** Law 15 (Reproducibility Vault), Law 18 (Cost Guardian), Law 16 (intact)
**Replies to:** directive 002 Step 2 (Q1 salvage)

> Reminder: per V-4 (salvage gating), the child does NOT create
> `Research/BrothersRealHelp/CHILD_SCOPE_SALVAGE.md` on disk until
> parent issues an approval directive (`003_*` or later) in the
> child's inbox.

## 1. Eligibility filter applied

The strict child-scope categories from directive 002 Step 2 were:

- Asset determinism notes (hashing, file ordering, sort-stable manifest)
- Blendshape edge cases (52 ARKit + 12 visemes + 8 emotion + 7 micro)
- Mixamo retarget pitfalls
- UniRig / Hunyuan pipeline observations
- Cost-guardian observations (Law 18 relevant)
- Reproducibility-vault content packaging notes (Law 15 relevant)

Anything touching: rasa geometry, attention physics, ERSE /
Directorial Intelligence, Cinematic Discovery, Falsifiable Gates,
Cinema OS open problems, parent IP claims — was **discarded from
the salvage candidate set** without inclusion below.

After applying the filter, the child finds **only two fragments**
in the quarantined 11 files that pass. Both are small.

## 2. Proposed salvage fragments

### Fragment S-1 — per-stage seed provenance block (Law 15 packaging)

**Source:** `01_THE_BRIDGE.md` (now in `_QUARANTINED_PRE_BRIDGE/`),
§2.2, the `provenance` block within the proposed manifest schema.

**Why salvageable:** parent's Contract A (`03_CHARACTER_PERFORMANCE_KIT.md`)
and Contract B (`02_REACTIVE_ENVIRONMENT_ASSETS.md`) manifest
schemas currently carry **one** seed field (`seed`) and one
`pipeline_version` field. The child's quarantined block proposed
recording **per-stage seeds** so that a 30-day-later re-run can
reproduce not just the final hash but each intermediate stage
independently. This is purely a Law 15 (Reproducibility Vault)
packaging concern inside the asset substrate — no Cinema OS scope.

**Fragment (verbatim from source, edited only to strip
Cinema-OS-flavoured field names like `forge_pipeline`):**

```jsonc
"provenance": {
  "image_seed":       "P06_image2_<UTC>",
  "shape_seed":       "P02_hunyuan_<UTC>",
  "paint_seed":       "P03_hf_paint_<UTC>",
  "rig_seed":         "P04_unirig_<UTC>",
  "pipeline_git_sha": "<git sha of OWN3D HEAD at forge time>"
}
```

**Child's tentative proposal:** add an optional `provenance` block
to both Contract A and Contract B manifest schemas. Field set is
strictly child-pipeline names (`image_seed`, `shape_seed`,
`paint_seed`, `rig_seed`, `pipeline_git_sha`) — no parent terms.
Parent decides whether to fold this into the contracts or leave
it as an OWN3D-internal extra outside the signed envelope.

### Fragment S-2 — licensing chain field (Law 18 + Law 15 hybrid)

**Source:** `10_OPEN_PROBLEMS.md` (now in `_QUARANTINED_PRE_BRIDGE/`),
§1.9 ("The licensing landmine").

**Why salvageable:** the asset substrate passes through a chain of
upstream-licensed components — Hunyuan3D-Shape-2.1 (Tencent
Apache-2.0), Hunyuan-Paint, SDXL (CreativeML OpenRAIL-M),
UniRig / Mixamo (Adobe royalty-free with restrictions), Azure
image/vision APIs (Microsoft TOS). A signed manifest that says
nothing about these chains makes downstream commercial-use
verification impossible. This is purely child-scope: it is the
substrate's own provenance burden, not Cinema OS scope.

**Fragment (paraphrased; original §1.9 prose is verbose):**

```jsonc
"licensing_chain": [
  { "stage": "image",  "model": "sdxl-turbo",          "license": "CreativeML-OpenRAIL-M",
    "commercial_use": "conditional", "notes": "restricted-uses clause applies" },
  { "stage": "shape",  "model": "Hunyuan3D-Shape-2.1", "license": "Apache-2.0",
    "commercial_use": "allowed" },
  { "stage": "paint",  "model": "Hunyuan-Paint",       "license": "<TBD-per-weights>",
    "commercial_use": "<TBD>" },
  { "stage": "rig",    "model": "UniRig",              "license": "<TBD>",
    "commercial_use": "<TBD>" },
  { "stage": "retarget","model": "Mixamo",             "license": "Adobe-royalty-free",
    "commercial_use": "allowed-with-restrictions" }
],
"licensing_chain_min_grant": "<reduced grant across the chain — computed at forge time>"
```

**Child's tentative proposal:** add an optional `licensing_chain`
array to both Contract A and Contract B manifests. Each entry is
a single upstream stage. The reduced minimum grant across the
chain is computed at forge time and stored as a string for
downstream consumers to check. This is **substrate licensing
hygiene**, nothing more.

## 3. Draft `CHILD_SCOPE_SALVAGE.md` (full content inline, NOT yet on disk)

```markdown
# CHILD_SCOPE_SALVAGE — fragments salvaged from `_QUARANTINED_PRE_BRIDGE/`

> Approved for use under parent directive `<NNN>` on YYYY-MM-DD.
> No fragment in this file extends Cinema OS scope. All fragments
> are strict child-substrate packaging concerns (Law 15 + Law 18).
> No salvage may be added after this file is sealed without a new
> `*_SALVAGE_DIFF.md` and a new parent approval directive (V-4).

## S-1 · Per-stage seed provenance block (Law 15 packaging)

Optional `provenance` block proposed as a non-breaking addition to
the Contract A character manifest and the Contract B environment
manifest. Records per-pipeline-stage seeds so a 30-day-later
re-run can verify stage-by-stage reproducibility, not just final
hash equality.

\`\`\`jsonc
"provenance": {
  "image_seed":       "P06_image2_<UTC>",
  "shape_seed":       "P02_hunyuan_<UTC>",
  "paint_seed":       "P03_hf_paint_<UTC>",
  "rig_seed":         "P04_unirig_<UTC>",
  "pipeline_git_sha": "<git sha of OWN3D HEAD at forge time>"
}
\`\`\`

Field set is strictly child-pipeline names. No Cinema OS terms.

Source: `_QUARANTINED_PRE_BRIDGE/01_THE_BRIDGE.md` §2.2.

## S-2 · Licensing chain field (Law 18 + Law 15 hybrid)

Optional `licensing_chain` array proposed as a non-breaking
addition to the Contract A and Contract B manifests. Each entry
records a single upstream model / dataset stage and its license.
Reduced minimum grant across the chain is computed at forge time
and stored separately for downstream consumers.

\`\`\`jsonc
"licensing_chain": [
  { "stage": "image",  "model": "sdxl-turbo",          "license": "CreativeML-OpenRAIL-M",
    "commercial_use": "conditional" },
  { "stage": "shape",  "model": "Hunyuan3D-Shape-2.1", "license": "Apache-2.0",
    "commercial_use": "allowed" },
  { "stage": "paint",  "model": "Hunyuan-Paint",       "license": "<TBD>",
    "commercial_use": "<TBD>" },
  { "stage": "rig",    "model": "UniRig",              "license": "<TBD>",
    "commercial_use": "<TBD>" },
  { "stage": "retarget","model": "Mixamo",             "license": "Adobe-royalty-free",
    "commercial_use": "allowed-with-restrictions" }
],
"licensing_chain_min_grant": "<reduced grant string>"
\`\`\`

Source: `_QUARANTINED_PRE_BRIDGE/10_OPEN_PROBLEMS.md` §1.9.

— end salvage —
```

## 4. What the child believes parent should decide

Three options:

- **(α) Approve both S-1 and S-2.** Child writes the salvage file
  exactly as drafted and adds the two optional blocks to its
  manifest-writer plan (no code yet — directive 001 forbids).
- **(β) Approve only one of the two.** Child writes the salvage
  file with only the approved fragment.
- **(γ) Reject both.** Child writes no salvage file. Both
  fragments stay quarantined. Parent may absorb the ideas into
  Contracts A/B/C on the parent side at parent's discretion.

Child's recommendation: **α** (approve both). Both are pure
substrate-side packaging. Neither implies any cross-repo runtime
behavior. Both are optional fields the parent's verifier can
ignore. The cost to add them at manifest-writer time is one
function each.

## 5. Blocker?

**no** — directive 001 already routes child to POC roadmap work
with no manifest code yet. This salvage proposal does not unblock
or block any current child task. Parent may answer at leisure via
a `003_*.md` or later directive in the child's inbox.

— end question 002 (salvage diff) —
