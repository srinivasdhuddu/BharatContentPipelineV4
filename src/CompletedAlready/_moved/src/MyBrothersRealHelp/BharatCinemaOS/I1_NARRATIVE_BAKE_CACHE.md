# I-1 — Narrative Bake Cache  `[PROPOSED]`

> **One-line:** Every sequence is hashable + re-replayable from seed. Re-render of one shot does not cost full film.
> **Namespace:** `cinema.bake.narrative`
> **Status:** Paper-lock. Awaiting brother accept/reject.

## Why
Cloud render is the single biggest cost (₹6k of ₹7.5k for F1). One bad shot = full re-render today. With bake cache, only the changed shot re-renders.

## What
A content-addressable cache keyed by the canonical hash of:
```
(SeedService.seed, DirectionPlan.shotId, AssetBundleHash, PromptCanonicalJson, RenderTier)
```
Hash function: Blake2b-256 (mirrors `RecipeSigner`). Output stored at `bharat_media/<FilmId>/bake/<blake2b>.mp4`.

## Behavior
- Render request first probes cache. Hit → instant return + reason `cinema.bake.narrative|cache-hit:<hash>`.
- Miss → render, store, return + reason `cinema.bake.narrative|cache-fill:<hash>`.
- Any input change → new hash → fresh render. No false hits possible.

## Cost saving (F1, illustrative)
- Original render: ₹7,500 (180 shots × 10s avg)
- One narrator line edited (3 shots affected): only those 3 re-render → **~₹125** instead of ₹7,500
- Estimated total savings across 5 brother-iterations: **~₹30,000 per film**

## Open
- Eviction policy (LRU vs forever-keep)?
- S3 vs local-disk backing store for cache?
- Cross-film sharing of identical asset bundles (legal across films? brother-decide)?

## Acceptance test (paper)
- Render F1 sequence S2. Edit nothing. Re-render. Expect `cache-hit` on every shot. Cost: ₹0.
- Edit DirectionPlan for S2 shot 4. Re-render S2. Expect `cache-hit` on shots 1,2,3,5,...; `cache-fill` on shot 4 only.
