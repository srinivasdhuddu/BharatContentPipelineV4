# N2 — RARG (Resolution-Adaptive Render Graph, BE-1) · LOCKED 2026-05-24

> Charter Rule 1: written **before** any N2 code.

Brother's trigger (verbatim): `brother proceed n2 rarg`.

Ladder context:
[PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md](PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md)
rung N2 · Innovation §16 of
[10_INNOVATIONS_BEYOND_RESEARCH.md](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md)
· Task spec
[TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md](TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md).

## 0. Goal (one sentence)

One scene-compile → five tier-finalizers (T720/T1080/T2K/T4K/T8K),
each deterministic per `(scene, seed, tier)`, each gated by N1's
`RenderTierGate`, all five binding as PCDU siblings under one
signed `RarFilmBundle` parent.

## 1. Sub-steps (sequential, locked)

| # | Sub-step | DoD |
|---|---|---|
| **N2.1** | `RenderTierDimensions` — width / height / fps lookup table for all five tiers (T720=1280×720, T1080=1920×1080, T2K=2560×1440, T4K=3840×2160, T8K=7680×4320 — all 24 fps). Pure-static helpers `Width(tier)`, `Height(tier)`, `FrameRate(tier)`. | constants pinned by gate. |
| **N2.2** | `RarSceneBundle` sealed record (opaque scene input hash + seed) + `BpfIntermediate` sealed record + `BpfIntermediateSigner` pure-static. Ns `cinema.render.bpf`. SchemaTag `cinema.render.bpf.intermediate.v1`. Tier-AGNOSTIC. | sign+verify roundtrip green. |
| **N2.3** | `RarGraphCompiler` pure-static. Ns `VL.render.rarg` (per task spec verbatim). `Compile(sceneBundle, seed) → BpfIntermediate`. Deterministic: same scene+seed → byte-identical BPF hash. | determinism witness green. |
| **N2.4** | `EncodedMaster` sealed record + `RarMasterSigner`. SchemaTag `cinema.render.master.v1`. Fields: `Tier, Width, Height, FrameCount, BpfIntermediateHashBlake2b, FilmId, MasterHashBlake2b, SignatureHex`. | sign+verify green. |
| **N2.5** | `RarFinalizer` pure-static. Ns `cinema.render.rarg.finalize`. `Finalize(bpf, tier, filmId, permission?, priorT4kPermission?, eExp, n)`: (a) calls `RenderTierGate.Authorize(tier, filmId, permission, eExp, n)`; (b) for T8K additionally requires `priorT4kPermission` valid T4K permission for SAME filmId or throws `cinema.render.rarg.finalize\|t8k-requires-prior-t4k`; (c) deterministically derives + signs `EncodedMaster`. T720 needs no permission (default lane). | tier dims correct + refusals correct. |
| **N2.6** | `RarFilmBundle` sealed record + `RarFilmBundleSigner.AssembleSiblings(filmId, parentNodeId, masters[])`. SchemaTag `cinema.render.film.bundle.v1`. Canonicalises masters sorted by tier-rank (T720→T8K) into bundle JSON; binds them by Blake2b → signs. | tamper one master → parent verify fails. |
| **N2.7** | Lock gate `tests/StackDiscipline/RargLockGate.cs`. Env `RUN_N2_LOCK=1`. Ns `n2.rarg.lock`. 12 facts G-N2-1..G-N2-12. | 12/12 green. Combined Phase U + Phase A + N1 + N2 = **75/75**. Full build clean, 0 BCO001 delta. |

## 2. The 12 falsifying facts (G-N2-1..G-N2-12)

1. **G-N2-1** — namespaces + schema tags + env flag pinned (rename-forbidden); all five tier dimensions correct.
2. **G-N2-2** — `BpfIntermediateSigner` sign+verify roundtrip green under charter triple.
3. **G-N2-3** — `RarGraphCompiler.Compile` deterministic — same scene+seed → byte-identical BPF hash.
4. **G-N2-4** — `RarGraphCompiler.Compile` differentiates seed — different seed → different BPF hash.
5. **G-N2-5** — `RarFinalizer` for T720 with NULL permission produces signed master with dims 1280×720, bound to BPF hash + FilmId.
6. **G-N2-6** — `RarFinalizer` REFUSES T1080 with NULL permission with EXACT reason `cinema.render.tier|permission-scope-violation` (N1 gate inherited).
7. **G-N2-7** — `RarFinalizer` ACCEPTS T2K with correctly-scoped signed T2K permission; master dims 2560×1440.
8. **G-N2-8** — `RarFinalizer` for all 5 tiers from one BPF → 5 distinct masters with correct distinct dims and distinct master hashes.
9. **G-N2-9** — `RarFinalizer` determinism — same `(bpf, tier, filmId)` produces byte-identical master hash + signature across replays.
10. **G-N2-10** — `RarFinalizer` T8K REFUSES without `priorT4kPermission` with EXACT reason `cinema.render.rarg.finalize|t8k-requires-prior-t4k`; accepts only when both T8K perm AND T4K precondition perm signed for same FilmId.
11. **G-N2-11** — `RarFilmBundleSigner.AssembleSiblings` — 5 tier masters → one signed bundle; tampering with ONE master's hash breaks bundle verify.
12. **G-N2-12** — Charter Rule 13 surveillance — `RarFilmBundle` public surface contains no `pixel` or `video` substring (audit record stays hash-only).

## 3. Honest scoping (Law 18)

- **No real renderer.** `RarGraphCompiler` + `RarFinalizer` produce **deterministic hash-based masters**, not pixels. The structural contract (one scene → five tier-correct, signed, deterministic, sibling-bound masters) is what N2 ships. Pixel emission is post-Blender, post-N11 BPF, deferred to ladder N17/POC.
- **No cloud dispatch.** Pure-static kernel only.
- **No live frame timing.** `FrameCount` defaults to deterministic stub `720` (30s × 24fps); real frame counts come from scene metadata in later rungs.
- **BPF (N11) preliminary stub.** `BpfIntermediate` here is a minimal scene+seed binding record. N11 will extend (per-tile reason-trace UV, linear EXR pointers, etc.). N2's BPF is forward-compatible (additive only — Law 15).

## 4. Charter compliance checklist (must all be true before commit)

- [ ] Sealed records, primary-ctor only.
- [ ] Pure-static signers + compiler + finalizer.
- [ ] Ns echoed in every reason string.
- [ ] Canonical JSON → Blake2b-256 → textbook RSA. Charter triple `D=2753, E=17, N=3233`.
- [ ] Fixed UTC fixture `2026-05-04T12:00:00Z`.
- [ ] No `--force`, no `--no-verify`.
- [ ] BCO001 baseline preserved (0 → 0).
- [ ] No deletion (Law 15) — only additions.
- [ ] Honest tally (Law 18).
- [ ] N1 (12/12), Phase A (12/12), Phase U (39/39) still green.

## 5. Verdict template

```
N2 SHIPPED — RARG (BE-1).
Files:  <links>
Gate:   12/12 G-N2 green, env RUN_N2_LOCK=1.
Regression: PhaseU 39/39, PhaseA 12/12, N1 12/12 → combined 75/75.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": real renderer (deferred), BPF full surface (N11),
cloud dispatch (deferred).
Next reserved trigger: `brother proceed n3 counterfactual contract`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N2 — RARG Resolution-Adaptive Render Graph
- Substrate folder: `src/SharedLibrary/Intelligence/Render/V1/Rarg/`
- Lock-gate file: `tests/StackDiscipline/RargLockGate.cs`
- Env flag: `RUN_N2_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
