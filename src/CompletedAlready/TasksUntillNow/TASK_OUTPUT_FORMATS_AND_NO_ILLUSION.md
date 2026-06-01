# TASK — Output Matrix · 30 Formats + 8 No-Illusion Attestations + Truth Ladder

| Field | Value |
|---|---|
| AIM ref | [`03_OUTPUT_MATRIX.md`](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md) |
| Where | `SharedLibrary.Intelligence.Cinema.V1.Format` + `PerformancePlan.NoIllusionAttestations` field + `TruthLadderResolver` |
| Phase | B (couples to Stream 1 / Taxonomy task) |
| % complete | **0 %** |
| Verdict | **NOT ACHIEVED** |

## The 30 + 1 output formats

| Tier | IDs | Description |
|---|---|---|
| **Illusion (1)** | F0 | Slideshow — **the only sanctioned cinematic illusion**. Operator must explicitly elect; **never a silent fallback**. |
| **Tier I — foundational (8)** | F1-F8 | Full 3D, 2.5D parallax, hybrid, stylised 2D, dialogue, mythological, atmospheric, dream/consciousness. |
| **Tier II — scale / intimacy / presence (6)** | F9-F14 | Massive battlefield, intimate micro-emotion, spiritual/divine, survival/harsh, psychological fracture, hyper-reality. |
| **Tier III — time / world / consciousness (8+)** | F15-F22 | Time-bending, persistent-world, memory-residue, mythopoetic, etc. |
| **Reserved (8)** | F23-F30 | Continuation slots; reserved for future embodiments. |

**Default runtime for F1-F30:** Blender 5.1 + EEVEE-Next. **Cycles** is allowed only for hero-shot formats (T13 + select F13/F14/F18/F20 hero passes).

## The 8 No-Illusion Attestations

**Every non-F0 output carries 8 signed truth attestations.** Any failure forces a **declared downgrade to F0** — never a silent slide-in.

| # | Attestation | What it means |
|---|---|---|
| 1 | `act` | Rigged character skeletal pose deltas frame-to-frame — not image interpolation. |
| 2 | `walk` | Real pose curves (root motion + foot IK), never image-space morph. |
| 3 | `react` | Character state responds to dialogue + environment. |
| 4 | `lipsync` | Phoneme-driven shape-key blending. |
| 5 | `env-react` | Environmental parameters shift with narrative state. |
| 6 | `camera-intent` | DCA (Dynamic Cinematic Attention) authored motion. |
| 7 | `bgm-adaptive` | Music intensity / instrumentation shifts at scored beats (ESP). |
| 8 | `vfx-contextual` | VFX triggered by emotional state (RVI), not stamped in post. |

Each attestation is a **field in the signed `PerformancePlan` receipt**. Tampering with any breaks the bundle hash.

## The Truth Ladder

Every output resolves to **exactly one** of:

1. **Real-cinema** — all 8 attestations pass + visual gate + reflective critique pass.
2. **Declared slideshow (F0)** — operator explicitly accepted illusion; honest disclosure signed in receipt.
3. **Refusal** — any attestation failure that operator did not downgrade ends in a **signed refusal record**. **No silent degradation. Ever.**

This is why the `Status` enum on every artefact is signed into canonical JSON (innovation #2 in [`10_INNOVATIONS_BEYOND_RESEARCH.md`](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md)).

## Cross-cell identity rule

A character (e.g. Krishna) rendered in T7 Telugu and T7 Hindi must terminate at the **same** `Character.NodeId` in the PCDU content-addressed DAG. Nativity changes embodiment (voice/gestures/idiom), **never identity**. See PCDU claim #11.

## Acceptance criteria

- `FormatId` enum typed for F0-F30 (append-only, see Contract D-2 in Taxonomy task).
- `NoIllusionAttestation` sealed record per attestation: `(AttestationKind, Pass: bool, EvidenceHash: byte[], ReasonTrace, Signature)`.
- `PerformancePlan.NoIllusionAttestations` is a frozen 8-element collection.
- `TruthLadderResolver.Resolve(PerformancePlan, OperatorAccept: bool?) → TruthVerdict` pure-static + signed; verdict ∈ {`RealCinema`, `DeclaredSlideshow`, `Refusal`}.
- A test fails the build if any non-F0 render path can emit a `FinalBundle` without all 8 attestations present (silent-downgrade prevention).

## Falsifying gates

- **Silent-downgrade gate** — synthetically null one attestation on a non-F0 path → pipeline emits `Refusal` receipt, **does not** render F0 unless operator explicitly downgrades.
- **Operator-downgrade gate** — operator-signed F0 downgrade → receipt carries the operator signature + `DeclaredSlideshow` status; absence of operator signature on a downgrade attempt → refusal.
- **Cross-cell identity gate** — Krishna in T7-Telugu and T7-Hindi → identical `Character.NodeId` (couples to PCDU claim #11).

## Why 221, not 30 or 1700

- More than 30 (story alone): Telugu kids show ≠ Hindi kids show with subtitles. **Nativity must be first-class.**
- Less than 1700 (story × nativity × format): formats are output **modes** of a (story, nativity) embodiment, not separate cells. Same `PerformancePlan` can render in F1 and F4 deterministically.

**221 is the identity surface. The format axis is the expression surface on top of it.**
