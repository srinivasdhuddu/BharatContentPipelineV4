# TASK_BHARAT_PIXEL_FORMAT (BPF — BE-2)

> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) + [`10_INNOVATIONS_BEYOND_RESEARCH.md` §15](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md).

## Why this exists

Cinema intermediates today are OpenEXR pixels plus a sidecar JSON. Tampering the pixel data after the fact and re-signing the sidecar is trivial. BPF binds pixels + reason-trace + signature into one file with one bundle hash. Tamper any pixel → signature breaks. The reason-trace channel makes every rendered pixel traceable back to the kernels that decided it.

## Scope

1. **BPF v1 container.** Sub-format of OpenEXR 3.x using custom attributes + a typed extra channel. Fields:
   - Standard linear scene-referred RGB(A) layers (32-bit float).
   - `BPF.ReasonUv` — an extra 16-bit channel per tile encoding a tile-id; the tile-id resolves to a row in the BPF reason-trace block.
   - `BPF.ReasonTraceBlock` — packed binary block (varint-prefixed) carrying reason-trace strings per tile, namespaced (`VL.render.rarg.tile.<x>.<y>`).
   - `BPF.ProvenanceClaim` — sealed-record JSON in attributes, signed.
   - `BPF.BundleHash` — Blake2b-256 over canonical concat (RGB pixels → ReasonUv → ReasonTraceBlock → ProvenanceClaim).
   - `BPF.Signature` — RSA over `BundleHash` (fixture `D=2753 E=17 N=3233`).

2. `BpfWriter` pure-static — writes a fresh BPF file from `(linearLayers, reasonTraceMap, provenance, seed, key)`. Idempotent on inputs.

3. `BpfReader` pure-static — reads + verifies signature + returns sealed `BpfIntermediate` record. Refuses to return content if signature fails; refusal is signed.

4. `BpfTileLookup` — given an `(x, y)`, returns the reason-trace strings for that tile in O(1).

5. **Interop note:** standard OpenEXR readers see normal pixel data and ignore the extra channels gracefully. We do **not** invent a new file extension; the file remains `.exr` and survives third-party tooling round-trips for read-only pixel access (re-write strips signature; reader detects and refuses).

## Definition of Done

- `BpfWriter` + `BpfReader` round-trip a fixture frame; bundle hash and signature verified.
- `Ns = "VL.bpf";` echoed in every `Reason`.
- Tamper test: flip one pixel byte → `BpfReader` returns signed refusal.
- Tile lookup test: 100 random `(x, y)` queries on a 1080p frame → reason strings non-empty, namespaced.
- Interop: load BPF in stock OpenEXR reader (e.g., `tinyexr`, ImageMagick) → pixels readable, custom channels visible as named attributes.
- Determinism: same inputs → byte-identical BPF bytes.

## Falsifying gates

- **G-BPF1:** Tamper any byte in RGB → signature fails.
- **G-BPF2:** Tamper reason-trace block → bundle hash mismatch.
- **G-BPF3:** Re-write via stock OpenEXR writer → reader detects stripped signature → signed refusal.
- **G-BPF4:** Reason-trace strings traceable to source kernel namespaces for every tile.

## Dependencies

- [TASK_STREAM_10_PCDU_AIM_LEDGER.md](./TASK_STREAM_10_PCDU_AIM_LEDGER.md) (signature primitives)

## Phase

C. Trigger phrase: `brother proceed bpf`.

## Honesty marker

No public film/game engine ships a signed cinema intermediate that binds pixels + reason-trace + signature. The patent surface (see `/memories/repo/ip-strategy.md`) is real. Status: **not started**.
