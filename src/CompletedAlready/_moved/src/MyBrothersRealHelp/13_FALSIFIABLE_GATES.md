# 13 — Falsifiable Gates (Consolidated SIL Test Inventory)

> Every claim in this folder is checked by at least one gate. Gates run under env flag `RUN_SIL_LOCK=1`. They use the `--filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService"` policy (Charter Rule 11).

---

## Test taxonomy

- **Unit gates** (.NET xUnit): per-engine algorithmic correctness on tiny fixtures.
- **Integration gates** (.NET xUnit): end-to-end SIL bundle for a fixture scene.
- **Replay gates** (.NET xUnit + on-disk PCDU): byte-identical replay over 30+ days.
- **Cinematography audit gates** (.NET xUnit, no Blender): 180°, eye-line, beat-boundary integrity on synthetic scenes.
- **Engagement A/B gates** (.NET xUnit, uses shipped EngagementKernel): composite uplift thresholds.
- **Playwright gate** (Playwright + Docker compose, RUN_SIL_LOCK=1): hero-shot rendering smoke + storyboard screenshot.
- **Sandbox/safety gate** (.NET xUnit + custom analyser): SIL has no network/clock/filesystem reads at runtime.

---

## Master gate inventory

### Engine 1 — Emotional Topology
- G1.1 Determinism: same `(seed, scene_hash)` → identical trajectory bytes.
- G1.2 Boundedness: every axis value ∈ `[-1, 1]`; no NaN/Inf.
- G1.3 Decay: with no impulses, all axes converge to 0 within scene horizon.
- G1.4 Impulse fidelity: at beat `t*` with impulse vector `v`, ET state at `t*+50ms` includes `≥ 0.85·v` contribution.
- G1.5 Nativity modulation: same scene under N2 vs N7 differs in dominant axis by ≥ 0.10 magnitude.
- G1.6 Counterfactual gradient: a small impulse perturbation produces a small bounded trajectory delta (Lipschitz check).

### Engine 2 — Attention Physics
- G2.1 Determinism (same seed, same scene → same fields).
- G2.2 Field boundedness: G(x,y,t) ∈ `[0,1]`.
- G2.3 Rival_delta correctness on synthetic two-well fixture.
- G2.4 Lead-look planting: head-turn keyframe present at `t* - lead_ms`.
- G2.5 AUC: predicted top well matches hand-annotated ground truth on 50 fixture frames with AUC ≥ 0.78 (baseline Itti-Koch ≈ 0.62).

### Engine 3 — Symbolic VFX Language
- G3.1 Determinism (same selector run → same token list).
- G3.2 Dictionary signature: `svl-v23.json` verifies under RecipeSigner.
- G3.3 Greedy conflict-free output: `conflicts_with` never co-occurs.
- G3.4 Max-tokens-per-shot ≤ 6.
- G3.5 Cliché-tax increment monotonic across emissions.
- G3.6 Nativity bonus applied (numeric assertion on fixture).
- G3.7 PolicyKernel hard-constraint enforcement: T8 kids never receives any token in the kids-forbidden list.

### Engine 4 — Soul Rhythm
- G4.1 Determinism.
- G4.2 Silence-window density ∈ `[8%, 22%]` across 25-min fixture reel.
- G4.3 Inter-scene `mean(phase_alignment_with_target) ≥ 0.85`.
- G4.4 Tempo factor ∈ `[0.7, 1.4]`.
- G4.5 Breath-lock precision ±2 frames in ≥ 95% cases.
- G4.6 Engagement uplift A/B SR-on vs SR-off ≥ 0.10.

### Engine 5 — Directorial Intelligence
- G5.1 Determinism.
- G5.2 180° audit: 0 violations in 100 fixture scenes.
- G5.3 Eye-line audit: 0 violations in 100 fixture scenes.
- G5.4 Engagement threshold: every emitted plan has composite ≥ 0.78.
- G5.5 Counterfactual presence: every shot has non-empty `counterfactual_summary`.
- G5.6 Replay invariance: plan from 30 days ago verifies + replays byte-identically today.
- G5.7 Signature roundtrip: `RecipeSigner.Verify(plan, sig) == true` for 100% of plans.
- G5.8 Conflict resolution: adversarial input produces valid plan via documented drops; no exception.

### Engine 6 — Cinematic Discovery
- G6.1 Cannot run at runtime: static analyser asserts `CinematicDiscoveryKernel` not reachable from `SilRequest.Handle()`.
- G6.2 Dictionary monotonic: `svl-v24` strict superset OR labelled-deprecation of `svl-v23`.
- G6.3 Replay invariance: `svl-v23` plan still verifies after `svl-v24` published.
- G6.4 Promotion uplift: every promoted token has ≥ 5% composite uplift on ≥ 3 fixture scenes.
- G6.5 No live LLM: production SIL has no network egress (sandbox test asserts).

### Interactive Worlds (file 10)
- G7.1 Determinism (same scene → identical `WorldReactionTrack`).
- G7.2 Boundedness: every track value in asset-declared `range`.
- G7.3 World-char handshake phase coupling ±2 frames in ≥ 95% cases.
- G7.4 Engagement uplift A/B world-react-on vs off ≥ 0.06.
- G7.5 Nativity coefficient assertion (T2 vs T7 ambient_kelvin shift).

### Characters That Act (file 11)
- G8.1 Manifest gate: rig without required channels rejected at ingest.
- G8.2 Verb-compile gate: every verb produces valid rig channel data; no nulls.
- G8.3 Determinism.
- G8.4 Audio-visual phase lock: visemes ±1 frame; breath ±2 frames; in ≥ 95% cases.
- G8.5 Emotion-envelope continuity: `|d(channel)/dt| ≤ 6.0 / second`.
- G8.6 Mixamo retarget round-trip pass.

### Determinism + Reason-trace contract (file 12)
- G9.1 SilBundle canonical JSON is stable (key order, whitespace) — byte-identical across runs.
- G9.2 Blake2b-256 hash determinism.
- G9.3 RSA sign+verify roundtrip (`D=2753, E=17, N=3233` for fixtures).
- G9.4 No reads from clock/network/fs at runtime (sandbox test asserts).
- G9.5 No NaN/Inf in any emitted numeric field.
- G9.6 Reason-trace coverage: every shot has ≥ 3 trace entries from distinct sub-namespaces.
- G9.7 Counterfactual coverage: every shot has ≥ 3 alternatives documented.

### Engagement A/B aggregate (the cinema gate)
- G10.1 25-min fixture reel rendered with **SIL on** vs **rule-based only** → SIL composite engagement ≥ +0.15 over baseline.
- G10.2 No category in T1..T13 has composite < 0.70 (no broken category).
- G10.3 No nativity lane has composite < 0.65 (no broken lane).

### Playwright storyboard gate
- G11.1 Under `RUN_SIL_LOCK=1`, docker compose up → render the rope/valley fixture scene → capture hero-shot screenshot → write `demo/SIL_STORY.md`.
- G11.2 Verify ≥ 4 shots present in the rendered output (proves DI cut authoring works end-to-end).
- G11.3 Verify storyboard MD includes one line per engine trace summary.

---

## How to invoke (locked command)

```powershell
$env:RUN_SIL_LOCK = "1"
dotnet test src/Tests/Intelligence.Sil.Tests.csproj `
  --filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService" `
  --logger "trx;LogFileName=sil-lock.trx"
```

Playwright gate:
```powershell
$env:RUN_SIL_LOCK = "1"
docker compose up -d --build
npx playwright test tests/ux-audit/sil-lock-demo/00-storyboard.spec.ts
```

---

## The single hard truth this file enforces

> **No engine ships without all its gates green.** No phase advances without all the previous phase's gates green. No "almost-done" promotions. Charter Rule 8.

If any gate goes red, the phase rolls back, the bundle is unsigned, and the kernel returns NaN with a frozen-reason — exactly like CIL hard constraint #4. Cinema does not ship dishonestly.

Continue to file 14.
