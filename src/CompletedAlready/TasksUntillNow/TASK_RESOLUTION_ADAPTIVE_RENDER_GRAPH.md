# TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH (RARG — BE-1)

> **Brother's directive (2026-05-22):** *"deliver the real quality cinema videos like default with 720p, 1080p, 2k, 4k, 8k even but code will be completed if user chooses any one will the output like that only. But we will be targetted 720p only but code should be supported for the user."*
> **AIM ref:** [`16_QUALITY_BUDGET_INNOVATION.md` §17](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md) + [`10_INNOVATIONS_BEYOND_RESEARCH.md` §16](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md).

## Why this exists

Cinema OS must support **all five tiers (T720 → T8K) from one scene graph** with deterministic seed-replay per tier. Today the system can only render T720. The codebase must complete the codepaths for T1080, T2K, T4K, T8K — guarded by signed `RenderTierPermission` — even though we ship only T720 in Film#1.

## Scope

1. `ResolutionTier` enum — `T720 | T1080 | T2K | T4K | T8K`.
2. `RarGraphCompiler` pure-static — `Compile(sceneBundle, tier, seed) → BpfIntermediate`. Resolution-independent stages (geometry / lighting / pressure / attention / acoustics) execute once; tier-dependent stages (sampling rate, pixel grid, encode params) parameterize by tier.
3. `BpfIntermediate` — see [TASK_BHARAT_PIXEL_FORMAT.md](./TASK_BHARAT_PIXEL_FORMAT.md) (BE-2). Linear scene-referred, tier-agnostic.
4. `RarFinalizer` pure-static — `Finalize(bpf, tier) → EncodedMaster`. Per-tier encode (H.264 / H.265 / AV1; bitrate ladder per tier).
5. `RarPcduRegistrar` — registers per-tier outputs as **siblings of one parent** `Film.NodeId@<tier>`. Parent hash binds them; tier downgrade or re-render is auditable.
6. **Permission gate.** Any non-T720 compile checks `RenderTierPermission` (AIM 16 §10) before GPU dispatch. T8K requires a prior T4K permission for the same `FilmId` to exist.
7. **No upres-from-low at master level.** Each tier is a clean render from BPF. Upscale lane (Topaz / BU) is for **distribution masters only**, not for the canonical PCDU artefact.

## Definition of Done

- `RarGraphCompiler` ships with `Ns = "VL.render.rarg";` echoed.
- Determinism: same `(seed, sceneBundle, tier)` → byte-identical encoded output. Hash-pinned test for all 5 tiers on a fixture scene.
- `BpfIntermediate` is reusable across tiers — produced once per scene, finalized N times for N tiers.
- PCDU sibling-node registration verified: Film#1 fixture renders T720 + T1080 + T2K + T4K + T8K → 5 sibling nodes with one parent.
- All 5 tier codepaths execute on a fixture scene as a unit test (no live cloud; CPU-side stub renderer permitted in CI).
- Default at deployment: T720 only; other tiers gated by `RenderTierPermission`.
- Cost-guardrail integration verified by attempting a non-permitted T4K compile → signed refusal record.

## Falsifying gates

- **G-RARG1:** All 5 tiers compile from one fixture scene → 5 signed encoded masters, dimensions correct, frame counts equal.
- **G-RARG2:** Same seed across 1000 reruns of T720 compile → byte-identical output hash.
- **G-RARG3:** Non-permitted T2K request → `RenderTierPermissionMissing` signed refusal record.
- **G-RARG4:** Tampered BPF → finalizer signature verification fails.
- **G-RARG5:** T8K request without prior T4K permission for same `FilmId` → signed refusal.

## Dependencies

- [TASK_BHARAT_PIXEL_FORMAT.md](./TASK_BHARAT_PIXEL_FORMAT.md) (BPF intermediate)
- [TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md](./TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md) (`RenderTierPermission`)
- [TASK_PCDU_12_CLAIMS_LEDGER.md](./TASK_PCDU_12_CLAIMS_LEDGER.md) (PCDU sibling registration)
- [TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md](./TASK_AUTONOMOUS_ARTISTIC_DIRECTOR.md) (consumes `TasteVector.PaletteSkew` at finalize)

## Phase

C-D. Trigger phrase: `brother proceed rarg`.

## Honesty marker

Film#1 ships at T720 only. T1080/T2K/T4K/T8K codepaths must be **complete and gated**, not exercised on cloud. The completeness claim is testable via the fixture-scene unit test that compiles all 5 tiers in CI.
