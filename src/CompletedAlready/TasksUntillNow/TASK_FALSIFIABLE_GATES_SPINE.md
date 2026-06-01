# TASK — Falsifiable Gates Spine · G1-G8 Master Gate Inventory

| Field | Value |
|---|---|
| AIM ref | [`18_FALSIFIABLE_GATES.md`](../../BharatCinemaOSAIM/18_FALSIFIABLE_GATES.md) |
| Where | `tests/IntegrationTests/Gates/` (new subtree) + xUnit `[Trait("Gate", "G<n>")]` attribute |
| Phase | cross-cutting (every other task ships its own gate; this task ships the **spine** + the cross-binding) |
| % complete | **~30 %** (G1, G2, G3, G4 shipped per [`08_HONEST_STATE.md`](../../BharatCinemaOSAIM/08_HONEST_STATE.md); G5 framework only; G6/G7/G8 not started) |
| Verdict | **PARTIAL** |

## The gate principle (locked)

> For any claim Cinema OS makes — about determinism, performance, cinematic capability, or cultural fidelity — **a reviewer must be able to write a single test that, if it passes, validates the claim, and, if it fails, falsifies the claim**. Claims without such tests do not enter the documentation.

## The 8 categories

| Code | Category | Owner | State |
|---|---|---|---|
| **G1** | Substrate determinism | Kernel + Innovation-Lock suite | ✅ shipped |
| **G2** | Signed-artefact tamper resistance | Signer + Verifier tests | ✅ shipped |
| **G3** | Real-binary smoke (Phase A) | `RCOS_REAL_BINARIES=1` smoke gate | ✅ shipped (8/0/0) |
| **G4** | Procedural-asset cross-machine byte-identity | Pae/V1 hash gates | ✅ shipped |
| **G5** | 221-matrix exhaustiveness | Matrix runner gate | 🟡 framework shipped; exhaustive coverage Phase F |
| **G6** | Cinematic-engine derivation (per epic E34-E51) | Unit gates | ⚪ 0 % |
| **G7** | Scene Invention Layer (per engine) | SIL gates | ⚪ 0 % |
| **G8** | PCDU 12-claim ledger | AIM ledger gates | ⚪ 0 % |

## G6 — per-epic falsifying gates (the 0 % work)

| Epic | Gate |
|---|---|
| E34 ENS | Two different `(beatId, seed)` pairs → measurably different 8-axis tensors; `LineageHash` stable under canonical JSON. |
| E35 CMS | Different emotional inputs → different muscle outputs (no constant-collapse). |
| E36 MEI | `EnvironmentParticipation.Derive(tensor)` for A≠B → measurably different env params. |
| E37 DCA | `CinematicAttention.Derive(tensor)` for A≠B → measurably different camera framing. |
| E38 ESP | BGM stems differ across two ENS curves; raga=Yaman seed=11 → expected fundamentals (PCDU claim #9). |
| E39 CMR | World state at t+1 reflects events from t (memory residue ledger has a row). |
| E40 PLE | Each of 17 nativities produces different grammar output for the same beat. |
| E42 SML | Symbolic motion differs by emotion axis. |
| E43 NES | Pressure-field evolution monotone under closed-form input. |
| E44 RPR | Phoneme-driven viseme has ≥ 12 distinct shape-key states triggered across Tamil+English vowel set. |
| E45 RVI | VFX activation differs by emotion (no constant-VFX bug). |
| E46 ETS | Time dilation correlates with ENS peak. |
| E47 UPC | Same `(StoryNode, NativityLane, Embodiment, ENS)` → byte-identical `PerformancePlan`; counterfactual branch differs from primary. |
| E49 ERSE | Discovery returns ≥ 1 alternative within budget and signs the alternative. |
| E50 ACS+CPBR | Audience-twin scoring differentiates between two beats with different emotional density. |
| E51 CRC | Reflection can flag and regenerate; converges in ≤ 3 iterations (PCDU claim #10). |

## G7 — SIL per-engine gates

Catalogued in [`TASK_SIL_SCENE_INVENTION_LAYER.md`](./TASK_SIL_SCENE_INVENTION_LAYER.md) — ET, AP, SVL, SR, DI, CD plus I7 (Interactive Worlds) and I8 (Characters That Act).

## G8 — PCDU 12-claim gates

Catalogued in [`TASK_PCDU_12_CLAIMS_LEDGER.md`](./TASK_PCDU_12_CLAIMS_LEDGER.md) — claims 1-12 with their falsifying tests.

## Acceptance criteria for this task (the spine work itself)

- `tests/IntegrationTests/Gates/` directory under charter filter, with one xUnit project per category.
- Every test is decorated `[Trait("Gate", "G<n>")]` so the suite can run by category: `dotnet test --filter "Gate=G6"`.
- A `GateInventoryAuditor` runs in CI and **fails** the build if any AIM claim in the master inventory does not have a `[Trait("Gate", ...)]`-decorated test.
- A signed `GateCoverageReport` is emitted per CI run with totals: passed / failed / pending per category.
- Reason-trace `Ns = "tests.gates.g<n>"`.

## Cross-bind

The Playwright phase gates (Charter Law 8) and the xUnit gates are **complementary**, not substitutes. Every phase ships both: a Playwright visual gate and an xUnit falsifying gate.
