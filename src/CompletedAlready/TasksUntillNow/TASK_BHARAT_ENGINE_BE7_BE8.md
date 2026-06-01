# TASK_BHARAT_ENGINE_BE7_BE8 — Cultural-Anisotropic Shader (CAS) + Tile Render Graph (TRG)

> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) BE-7 and BE-8.
> **Bundled** because both are surgical extensions to existing rendering surfaces — neither warrants a full standalone task at this maturity.

---

## BE-7 — Cultural-Anisotropic Shader (CAS)

### Why this exists

Material BRDFs today are nativity-blind: gold renders the same in Vrindavan T7 and Lanka T7. Cultural drift, when it exists, is expressed only as palette / texture swaps. CAS adds a **per-nativity anisotropy axis** to the shader so the same material can carry signed cultural variation in highlight rolloff, specular falloff, fresnel curvature.

### Scope

1. `CulturalAnisotropyTerm` sealed record — `(NativityLane, AnisotropyAlpha, AnisotropyBeta, RotationDegrees, SigBlake2B256)`.
2. `CasMaterial` sealed record — wraps a base PBR material + a list of per-nativity `CulturalAnisotropyTerm` entries.
3. Blender / OSL shader node implementing the anisotropy term. Deterministic on inputs.
4. Reason-trace `Ns = "VL.shader.cas";` echoed per material instance per nativity.
5. Fixture: gold material in Vrindavan T7 vs Lanka T7 → distinct rendered highlights, reason-traced.

### Definition of Done

- `CasMaterial` round-trips through BPF and signs cleanly.
- 2-nativity fixture test produces 2 distinct rendered frames with traceable difference.
- No anisotropy term → CAS falls back to base PBR; this is the safe default.

### Falsifying gates

- **G-CAS1:** Same `(material, nativity, seed)` → byte-identical render output.
- **G-CAS2:** Tampered `CulturalAnisotropyTerm` → signature failure on material load.
- **G-CAS3:** Fixture A/B (Vrindavan vs Lanka gold) — visually distinct + reason-traced.

### Phase

E. Trigger phrase: `brother proceed cas shader`.

---

## BE-8 — Tile Render Graph (TRG)

### Why this exists

Today a single-pixel prompt change forces a full-frame re-render. TRG subdivides the frame into tiles (e.g., 64×64), assigns each tile its own PCDU sub-node, caches its render output by `tile_input_hash`. On re-derive, only tiles whose inputs changed are re-rendered. Iteration cost collapses.

### Scope

1. `TileId` = `(FrameId, TileX, TileY)`.
2. `TileInputBundle` sealed record — geometry slice hash + light slice hash + character slice hash + seed + tier. Canonical-hashed.
3. `TileCache` — disk-backed cache keyed by `blake2b256(TileInputBundle)`. Cached value is a BPF tile slice (pixels + reason-trace + signature).
4. `TrgScheduler` — diffs current `TileInputBundle[]` vs cache; dispatches only dirty tiles to RARG.
5. PCDU sibling-node structure: a frame node has child tile nodes; tile node hashes roll up to frame hash.
6. Reason-trace `Ns = "VL.render.trg";` echoed per tile.

### Definition of Done

- `TrgScheduler` correctly identifies dirty tiles in a synthetic 2-prompt iteration test.
- Tile cache hit returns byte-identical BPF slice.
- Frame hash equals roll-up of tile hashes (Merkle invariant).
- Iteration test: change one character pose at one screen position → only ~5–15% of tiles re-render; rest hit cache.

### Falsifying gates

- **G-TRG1:** Tile cache deterministic — same input → same cached output.
- **G-TRG2:** Merkle roll-up — frame hash = blake2b256(canonical tile-hash concat).
- **G-TRG3:** Iteration test — only dirty tiles re-render; reason-trace per tile shows cache-hit vs render-from-scratch.
- **G-TRG4:** Tamper a cached tile → signature failure on load; tile re-renders.

### Phase

D-E. Trigger phrase: `brother proceed tile graph`.

---

## Joint honesty marker (BE-7 + BE-8)

Both subsystems are surgical extensions to existing rendering surfaces. Until shipped, cultural drift is expressed by palette-only swaps (BE-7 absent) and any prompt edit re-renders the full frame (BE-8 absent). Status of both: **not started**.
