# N9 LOCKED PLAN — Karana Verb Library (KVL, BE-6)

Locked 2026-05-24. Trigger fired by Brother (verbatim):
`brother proceed n9 kvl`.

> **Correction:** N8 plan glossed N9 as "Karya–Vichara Loop". The
> ladder source-of-truth file
> `src/MyBrotherMemory/PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md`
> row N9 is **KVL = Karana Verb Library** (108 Natyashastra
> acting verbs). This plan follows the correct binding.

## Source authority

- `BharatCinemaOSAIM/06_TECH_STACK.md` §9 BE-6:
  *"Sealed library of ~108 Indic acting verbs (Natyashastra
  karanas + Bharatanatyam mudras + cinema grammar). Each verb =
  deterministic blendshape-keyframe template. Fills
  `CharacterKit.PermittedVerbs`."*
- `BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md` §15 BE-6.
- `src/MyBrotherMemory/TASK_KARANA_VERB_LIBRARY.md` —
  KaranaVerbId enum (108 min), KaranaVerbTemplate record,
  KaranaVerbBaker pure-static, PCDU PermittedVerbs binding,
  G-KVL1..G-KVL4, honesty marker: "108 verbs is craft work…
  until the manifest is signed and reviewed, the library is a
  stub. First 9 verbs ship in Film#1; remaining 99 are
  post-Film#1 work."
- `src/MyBrotherMemory/INNOVATION_PLAN_WEEK.md` I3:
  *"Hand-author 27 verbs (3 per rasa) with Natyashastra
  references; brother adds remaining 81 or scopes to 27 for
  Film#1."*

## Five hard alignments

1. **Charter Rule 13 (no `pixel`/`video`/`frame` substring on
   audit surfaces).** `KeyframeCount` is FORBIDDEN — the
   substring "frame" trips G-N9-12. We use `StepCount` for the
   time dimension and `ChannelCount` for blendshape+skeleton
   width, identical to N8 BAL convention.
2. **Charter Rule 4 (determinism).** Pure-static Baker; all FP
   rounded `1e-6` `ToEven`; pose channel values derived from
   `Blake2b(manifestHash || 0x00 || proportionsHash || 0x00 ||
   verbId || intensityBE4 || durationBE4 || seedBE8 ||
   stepBE4 || channelBE4)`. No Random, no clock. Canonical pose
   track = int32 LE × 1e6 with `[-1,+1]` clamp.
3. **Law 15 additive.** New namespace
   `SharedLibrary.Intelligence.Kvl.V1.Library`. Zero edits to
   N1..N8 surfaces or to any existing PCDU CharacterKit code.
4. **Single family audit signal.**
   `cinema.kvl|verb-violation` (mirrors N7/N8 pattern).
5. **Aligned to N5/N6 rasa canon (8 rasas, no vira).** The
   v0 manifest ships 8 verbs, one per canonical rasa:
   `karana-adbhuta-v0`, `karana-bhayanaka-v0`,
   `karana-bibhatsa-v0`, `karana-hasya-v0`, `karana-karuna-v0`,
   `karana-raudra-v0`, `karana-shanta-v0`, `karana-shringara-v0`.
   Catalogue size 108 declared (per TASK doc); Implemented set
   = these 8. Other 100 IDs `karana-reserved-NNN-v0` refuse
   Bake with `verb-not-implemented`. Honest stub vs working
   kernel separation, same shape as N7's
   bansuri/veena/mridangam/tabla/tanpura stubs.

## Sub-steps N9.1 .. N9.8

- **N9.1** `KaranaVerbCatalogue.cs` — static class.
  `Implemented` = the 8 rasa-aligned verb IDs (ordinal-sorted).
  `Catalogue` = `Implemented` ∪ 100 reserved IDs (ordinal sort).
  `IsImplemented(verbId)`, `IsInCatalogue(verbId)`.
- **N9.2** `KaranaVerbTemplate.cs` — sealed record manifest
  entry: `(string VerbId, int IntensityMinBp, int IntensityMaxBp,
  int DurationMinMilli, int DurationMaxMilli, int BlendshapeCount,
  int SkeletonChannelCount, string CulturalLane)`. No nested
  signing — templates live INSIDE the signed manifest.
- **N9.3** `KaranaVerbManifest.cs` + `KaranaVerbManifestSigner.cs` —
  SchemaTag `cinema.kvl.manifest.v1`, Ns `cinema.kvl.manifest`.
  Body `TemplatesCsv` = canonical CSV
  `verbId:imnBp:imxBp:dmnMs:dmxMs:bsCount:skChCount:lane`
  semicolon-delimited, ordinal-sorted by `verbId`. Assemble
  refuses: `templates-empty`, `template-csv-malformed`,
  `verb-id-not-in-catalogue`, `verb-id-duplicate`,
  `intensity-range-malformed`, `duration-range-malformed`,
  `blendshape-count-non-positive`, `skeleton-channel-non-positive`.
- **N9.4** `CharacterProportions.cs` +
  `CharacterProportionsSigner.cs` — SchemaTag
  `cinema.kvl.proportions.v1`, Ns `cinema.kvl.proportions`.
  Fields: `(string ProportionsBodyJson, string PermittedVerbsCsv,
  string ProportionsHashBlake2b, string SignatureHex)`.
  `PermittedVerbsCsv` = ordinal-sorted comma-CSV of verb IDs.
  Assemble refuses: `proportions-body-empty`,
  `permitted-empty`, `permitted-verb-not-in-catalogue`,
  `permitted-duplicate`.
- **N9.5** `PoseTrackBundle.cs` + `PoseTrackBundleSigner.cs` —
  SchemaTag `cinema.kvl.posetrack.v1`, Ns `cinema.kvl.posetrack`.
  Signed bake receipt: `(string SceneNodeId, string
  ManifestHashBlake2b, string ProportionsHashBlake2b, string
  VerbId, int IntensityBp, int DurationMilli, long Seed,
  int StepCount, int ChannelCount, int PoseSampleCount, string
  PoseTrackHashBlake2b, string BundleHashBlake2b, string
  SignatureHex)`. Raw pose track NOT carried — only its
  Blake2b. Replayable from the 6-tuple identity.
- **N9.6** `KaranaVerbBaker.cs` — pure-static. Ns `cinema.kvl`.
  `Bake(manifest, proportions, verbId, intensityBp, durationMilli,
  sceneNodeId, seed) → PoseTrackBundle (unsigned)`.
  Refusals: `manifest-unsigned`, `proportions-unsigned`,
  `scene-node-id-empty`, `verb-not-in-manifest`,
  `verb-not-implemented`, `verb-not-permitted-for-character`,
  `intensity-out-of-template-range`,
  `duration-out-of-template-range`. **StepCount** computed
  deterministically from `(durationMilli * 60 + 999) / 1000`
  (60 Hz pose sampling — locked v0 constant `PoseHz=60`).
  **PoseSampleCount = StepCount × ChannelCount** where
  `ChannelCount = BlendshapeCount + SkeletonChannelCount`.
  Each channel value `v[step,ch]` derived from
  `Blake2b(manifestHash || 0x00 || proportionsHash || 0x00 ||
  ASCII(verbId) || 0x00 || intensityBE4 || durationBE4 ||
  seedBE8 || stepBE4 || channelBE4)[0]` mapped to `[-1,+1]` via
  `(b/127.5 − 1.0)`, scaled by `intensityBp/10000`, rounded to
  1e-6. Canonical encoding int32 LE × 1e6.
- **N9.7** `KaranaVerbGate.cs` — Ns `cinema.kvl.verb.gate`,
  FamilyNs `cinema.kvl`, AuditDetail `verb-violation`. 9 rules:
  (a) manifest sig verifies; (b) proportions sig verifies;
  (c) bundle sig verifies; (d) bundle.ManifestHash ==
  manifest.ManifestHashBlake2b; (e) bundle.ProportionsHash ==
  proportions.ProportionsHashBlake2b; (f) verbId IS in manifest
  AND in proportions.PermittedVerbsCsv;
  (g) intensity/duration within template ranges;
  (h) re-Bake reproduces `PoseTrackHashBlake2b` AND
  `PoseSampleCount` byte-for-byte (G-KVL1); (i) bundle.StepCount
  == `(DurationMilli * 60 + 999) / 1000`.
- **N9.8** `tests/StackDiscipline/KaranaVerbLockGate.cs` — env
  `RUN_N9_LOCK=1`, Ns `n9.kvl.verb.lock`, 12 facts
  G-N9-1..G-N9-12.

## G-N9 facts (12)

- **G-N9-1** (ungated) pins: env flag, Ns, schema tags,
  family-audit, Catalogue.Count == 108, Implemented.Count == 8,
  Implemented[0] == "karana-adbhuta-v0",
  `KaranaVerbBaker.PoseHz` == 60.
- **G-N9-2** `KaranaVerbManifestSigner` sign+verify roundtrip
  on the 8-verb canonical body.
- **G-N9-3** `CharacterProportionsSigner` sign+verify roundtrip.
- **G-N9-4** `PoseTrackBundleSigner` sign+verify on hand-built
  bundle.
- **G-N9-5** `Bake` produces sig-verifiable bundle byte-bound to
  (manifest, proportions, verbId, intensity, duration, scene,
  seed).
- **G-N9-6** Determinism (G-KVL1): same inputs twice → identical
  `PoseTrackHashBlake2b` + `BundleHashBlake2b`.
- **G-N9-7** Counterfactual seed: flipping seed changes
  `PoseTrackHashBlake2b`.
- **G-N9-8** Counterfactual intensity: 4000bp vs 8000bp →
  different `PoseTrackHashBlake2b`.
- **G-N9-9** Gate REFUSES bake of non-permitted verb
  (G-KVL4) — Baker direct call throws
  `cinema.kvl|verb-not-permitted-for-character` (refusal-at-Bake,
  before Gate sees it — and the message uses the Baker's
  Ns="cinema.kvl" namespace which IS the family namespace, so
  the audit string starts with `cinema.kvl|`).
- **G-N9-10** Gate REFUSES bundle bound to a TAMPERED manifest
  (G-KVL2) — re-sign manifest after editing one template's
  IntensityMaxBp → new ManifestHash → bundle.ManifestHash no
  longer binds → `cinema.kvl|verb-violation`.
- **G-N9-11** Gate REFUSES bundle whose `PoseTrackHashBlake2b`
  doesn't reproduce on re-Bake. Construction: take valid
  bundle, mutate `PoseTrackHashBlake2b = "AA"×32`, re-Sign via
  `PoseTrackBundleSigner.Sign` so signature verifies, then call
  Validate → rule (h) trips `cinema.kvl|verb-violation`.
- **G-N9-12** (ungated) Charter Rule 13 reflection check on
  `typeof(KaranaVerbTemplate), typeof(KaranaVerbManifest),
  typeof(CharacterProportions), typeof(PoseTrackBundle)` — no
  `pixel`/`video`/`frame` substring on any public property name.

## Definition of Done (rung-local)

- 12/12 G-N9 green with `RUN_N9_LOCK=1`.
- Combined regression with 15 env flags
  (Phase U 5 + Phase A 1 + N1..N9 = 9 rungs):
  **353 + 12 = 365 passed / 0 failed**.
- Full solution build: 0 errors, 0 new BCO001 delta.
- Repo memory `/memories/repo/pre-filmone-ladder.md` updated.

## Honest "NOT done" (Law 18 — must be in verdict)

- 100 of 108 catalogue verb IDs are reserved-stub (refuse Bake
  with `verb-not-implemented`). Only the 8 rasa-aligned
  Implemented verbs bake. TASK doc honesty marker matches.
- No real Natyashastra-authored blendshape/skeleton keyframe
  values — channel values are Blake2b-derived deterministic
  noise modulated by intensity. The shape is correct; the
  artistic content is brother's I3 hand-author work.
- No Bharatanatyam mudra hand sub-skeleton breakdown.
- No cross-nativity variant baking (G-KVL3 deferred — manifest
  carries `CulturalLane` per template but Baker does NOT yet
  branch on it; one template per verb).
- No PCDU CharacterKit wiring (proportions+permitted-verbs is
  a SHIM in CharacterProportions until PCDU integration ships).
- No 60 fps real-mocap timing curve — uniform 60 Hz sampling,
  linear amplitude. No ease-in/ease-out, no anticipation/overshoot.
- One signed PoseTrackHash per bake; no per-channel attribution
  audit.

## Reserved next trigger (NEVER fire unless Brother says verbatim)

`brother proceed n10 antaranga` (N10 = §11 Antaranga + refusal
ledger).

## Verdict template

```
N9 SHIPPED — Karana Verb Library (KVL v0, contract+8 implemented).
Files:  <links>
Gate:   12/12 G-N9 green, env RUN_N9_LOCK=1.
Regression: PhaseU 39 + PhaseA 12 + N1..N9 = 9×12 → 365 total.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": 100/108 verbs reserved-stub; no real
Natyashastra keyframe values (Blake2b-derived noise only);
no mudra hand sub-skeleton; no cross-nativity variant baking;
no PCDU CharacterKit wiring; uniform 60 Hz sampling with no
ease curves; one bundle hash, no per-channel attribution.
Next reserved trigger: `brother proceed n10 antaranga`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N9 — Karana Verb Library (KVL)
- Substrate folder: `src/SharedLibrary/Intelligence/Kvl/V1/Library/`
- Lock-gate file: `tests/StackDiscipline/KaranaVerbLockGate.cs`
- Env flag: `RUN_N9_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
