# N10 LOCKED PLAN — Antaranga 13th-loka + Soul-Affinity Refusal Ledger

Locked 2026-05-24. Trigger fired by Brother (verbatim):
`brother proceed n10 antaranga`.

Ladder row N10 (PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md):
**§11 + §13 — Antaranga 13th-loka + soul-affinity refusal ledger.**

## Source authority

- `BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md` §11
  *"A virtual environment data structure bound by reference to a
  character soul, whose geometry, lighting timeline, and populated
  entities are procedurally derived from the character's signed
  `resonance_state`."*
- `BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md` §13
  *"Each loka `soul_manifest.json` carries a `soul_affinity` table
  mapping character soul-ids to permission scores in `[0.0, 1.0]`.
  An affinity of `0.00` means the render farm refuses to render
  that character inside that loka, and the refusal is written to a
  signed audit ledger."*
- `src/MyBrotherMemory/TASK_ANTARANGA_13TH_LOKA.md` §6 Acceptance.
- Note: A36 supersedes A10's *separate-13th-record-type* framing;
  the spec keeps Antaranga as a parent-soul-bound derivation. v0
  honours this: `AntarangaScene` carries `ParentSoulRef` and is
  derived from a signed `ResonanceState`. The §21 "axis-flip"
  unification with `BrfState` lands later (Phase 28+, post-N17).

## Five hard alignments

1. **Charter Rule 13.** No `pixel`/`video`/`frame` substring on
   audit surfaces. Use `StepCount` for the time dimension,
   `EntityCount` for populated walking figures, `LightingMotifCsv`
   (NOT `LightingFrames`).
2. **Charter Rule 4.** Pure-static `AntarangaGenerator`; all
   derived bytes from `Blake2b(resonanceHash || 0x00 ||
   nativityAscii || 0x00 || seedBE8 || stepBE4)`. No Random,
   no clock.
3. **Law 15 additive.** New namespace
   `SharedLibrary.Intelligence.Antaranga.V1.World`. Zero edits to
   N1..N9 surfaces. PCDU character-soul-manifest wiring is
   acknowledged as deferred; v0 treats `ResonanceState.SoulId` as
   the parent-soul-ref surrogate.
4. **Single family audit signal.** `cinema.antaranga|world-violation`
   covers both `AntarangaGate` (procedural-replay drift) and
   `RefusalRecord` (signed ledger tamper).
5. **Refusal-as-first-class-artefact (§13).** `WorldKernel.PermitEntry`
   returns either `(allowed=true, null)` or
   `(allowed=false, RefusalRecord)`. The refusal record is
   signed under the same Charter RSA key as the renders that did
   happen — "render farm declines and signs the decline."

## Sub-steps N10.1 .. N10.9

- **N10.1** `LokaCatalogue.cs` — static class with the 12 outer
  loka IDs (Vrindavan…Utsava) ordinal-sorted. `IsLoka(id)`.
  Honest stub: 12 IDs only, no per-loka manifest fixtures
  authored (manifest authoring is brother's `shared/prompt_library/
  lokas/` work). Antaranga is NOT in the catalogue — it is
  parent-soul-bound, not a 13th outer loka.
- **N10.2** `WorldSoulManifest.cs` + `WorldSoulManifestSigner.cs` —
  SchemaTag `cinema.antaranga.loka.v1`, Ns `cinema.antaranga.loka`.
  Fields: `(Schema, LokaId, RasaDominantCsv, RasaForbiddenCsv,
  SoulAffinityCsv, MaxConcurrentSouls, SupportsAntarangaDescent,
  ManifestHashBlake2b, SignatureHex)`. `SoulAffinityCsv` =
  `soulId:affinityBp;…` ordinal-sorted by soulId, `affinityBp` in
  `[0, 10000]`. Refusals: `loka-id-not-in-catalogue`,
  `rasa-dominant-empty`, `affinity-csv-malformed`,
  `affinity-out-of-range`, `affinity-soul-duplicate`,
  `max-concurrent-non-positive`.
- **N10.3** `ResonanceState.cs` + `ResonanceStateSigner.cs` —
  SchemaTag `cinema.antaranga.resonance.v1`, Ns
  `cinema.antaranga.resonance`. Fields: `(Schema, SoulId,
  RasaHistoryCsv, UnresolvedVerbsCsv, RelationshipsCsv,
  StateHashBlake2b, SignatureHex)`. `RasaHistoryCsv` =
  `rasa:weightBp;…` ordinal-sorted, weight 0..10000.
  `UnresolvedVerbsCsv` = verb ids comma-sorted.
  `RelationshipsCsv` = `soulId:depthBp;…` sorted. Refusals:
  `soul-id-empty`, `rasa-history-empty`,
  `rasa-history-malformed`, `relationships-malformed`,
  `unresolved-verbs-malformed`.
- **N10.4** `RefusalRecord.cs` + `RefusalRecordSigner.cs` —
  SchemaTag `cinema.antaranga.refusal.v1`, Ns
  `cinema.antaranga.refusal`. Fields: `(Schema, LokaId, SoulId,
  AffinityBp, RequestedAction, RefusalReason,
  RecordHashBlake2b, SignatureHex)`. Refusal codes: `loka-id-empty`,
  `soul-id-empty`, `affinity-out-of-range`,
  `requested-action-empty`, `refusal-reason-empty`.
- **N10.5** `AntarangaScene.cs` + `AntarangaSceneSigner.cs` —
  SchemaTag `cinema.antaranga.scene.v1`, Ns
  `cinema.antaranga.scene`. Fields: `(Schema, ParentSoulRef,
  ResonanceHashBlake2b, NativityLane, Seed, StepCount,
  EntityCount, LightingMotifCsv, GeometryGeneratorHashBlake2b,
  BundleHashBlake2b, SignatureHex)`. Raw geometry NOT carried —
  only `GeometryGeneratorHashBlake2b`. `LightingMotifCsv` =
  semicolon-separated hex 4-byte motifs per step.
- **N10.6** `WorldKernel.cs` — pure-static. Ns
  `cinema.antaranga.world`. `PermitEntry(manifest, soulId,
  requestedAction) → (bool allowed, RefusalRecord? refusal)`.
  - manifest unsigned → throws `cinema.antaranga.world|manifest-unsigned`.
  - whitespace soulId → throws `cinema.antaranga.world|soul-id-empty`.
  - whitespace requestedAction → throws `cinema.antaranga.world|requested-action-empty`.
  - parses `SoulAffinityCsv`; lookup soulId. If absent OR
    `affinityBp == 0` → returns `(false, RefusalRecord
    assembled-unsigned)` with `RefusalReason="soul-affinity-zero"`
    or `"soul-not-in-affinity-table"`. Else → `(true, null)`.
- **N10.7** `AntarangaGenerator.cs` — pure-static. Ns
  `cinema.antaranga`. `Derive(resonance, nativityLane, seed) →
  AntarangaScene (unsigned)`.
  - resonance unsigned → `resonance-unsigned`.
  - whitespace nativityLane → `nativity-lane-empty`.
  - `stepCount = 60` const.
  - `entityCount` = number of comma-separated tokens in
    `resonance.RelationshipsCsv` (0 if empty).
  - For each step: `digest = Blake2b(resonanceHashAscii || 0x00 ||
    nativityLaneAscii || 0x00 || seedBE8 || stepBE4)`. Motif =
    first 4 bytes of digest as 8-hex chars uppercase.
    LightingMotifCsv = `motif0;motif1;…motif59`.
  - `geometryGeneratorHash` = `Blake2b(resonanceHashAscii || 0x00
    || nativityLaneAscii || 0x00 || seedBE8 || stepCountBE4 ||
    entityCountBE4 || allMotifBytes)`.
  - Returns `AntarangaSceneSigner.Assemble(...)`.
- **N10.8** `AntarangaGate.cs` — Ns `cinema.antaranga.gate`,
  FamilyNs `cinema.antaranga`, AuditDetail `world-violation`.
  Rules:
  - (a) resonance sig verifies.
  - (b) bundle sig verifies.
  - (c) `bundle.ResonanceHashBlake2b == resonance.StateHashBlake2b`.
  - (d) `bundle.ParentSoulRef == resonance.SoulId`.
  - (e) `bundle.StepCount == 60`.
  - (f) re-Derive reproduces `GeometryGeneratorHashBlake2b` AND
    `LightingMotifCsv` AND `EntityCount` byte-for-byte.
  Failure → `throw InvalidOperationException("cinema.antaranga|world-violation")`.
  Also: `static ValidateRefusal(manifest, refusal, eExp, n)` —
  manifest verifies, refusal verifies,
  `refusal.LokaId == manifest.LokaId`, refusal.AffinityBp
  matches `SoulAffinityCsv` lookup (0 or missing). Failure →
  same family violation.
- **N10.9** `tests/StackDiscipline/AntarangaLockGate.cs` — env
  `RUN_N10_LOCK=1`, Ns `n10.antaranga.world.lock`. 12 facts.

## G-N10 facts (12)

- **G-N10-1** (ungated) pins: env flag, Ns, all SchemaTags,
  all signer Ns, FamilyNs `cinema.antaranga`, AuditDetail
  `world-violation`, `LokaCatalogue.Lokas.Count == 12`,
  `LokaCatalogue.Lokas[0] == "loka-ayodhya"`,
  `AntarangaGenerator.StepCount == 60`.
- **G-N10-2** (gated) `WorldSoulManifestSigner` roundtrip on a
  Vrindavan-style manifest with a 4-entry SoulAffinityCsv.
- **G-N10-3** (gated) `ResonanceStateSigner` roundtrip on an
  Arjuna-style resonance.
- **G-N10-4** (gated) `RefusalRecordSigner` roundtrip on a
  hand-built refusal.
- **G-N10-5** (gated) `AntarangaSceneSigner` roundtrip on a
  hand-built scene (LightingMotifCsv synthesised by 60 ";"-joined
  "AABBCCDD" placeholders).
- **G-N10-6** (gated) `WorldKernel.PermitEntry` ADMITS Krishna
  into Vrindavan when `soulAffinity[krishna] = 9900`.
- **G-N10-7** (gated) `WorldKernel.PermitEntry` REFUSES Ravana
  from Vrindavan when `soulAffinity[ravana] = 0`. Returns
  `(false, refusal)`; refusal can be signed and verified;
  `refusal.RefusalReason == "soul-affinity-zero"`.
- **G-N10-8** (gated) `WorldKernel.PermitEntry` REFUSES soul
  absent from the affinity table with
  `RefusalReason == "soul-not-in-affinity-table"`.
- **G-N10-9** (gated) `AntarangaGenerator.Derive` is
  deterministic: two derives with same (resonance, lane, seed)
  produce byte-identical `GeometryGeneratorHashBlake2b`,
  `LightingMotifCsv` and `BundleHashBlake2b` after signing.
- **G-N10-10** (gated) Counterfactual seed: `seed=100` vs
  `seed=200` → different `GeometryGeneratorHashBlake2b`.
- **G-N10-11** (gated) `AntarangaGate.Validate` REFUSES a scene
  whose `GeometryGeneratorHashBlake2b` no longer reproduces.
  Mutate the field to `"A"×64`, re-sign so signature verifies,
  call Validate → throws `cinema.antaranga|world-violation`.
- **G-N10-12** (ungated) Charter Rule 13 reflection on
  `typeof(WorldSoulManifest), typeof(ResonanceState),
   typeof(RefusalRecord), typeof(AntarangaScene)` — no
  `pixel`/`video`/`frame` substring.

## Definition of Done (rung-local)

- 12/12 G-N10 green with `RUN_N10_LOCK=1`.
- Combined regression with 16 env flags
  (Phase U 5 + Phase A 1 + N1..N10 = 10 rungs):
  **365 + 12 = 377 passed / 0 failed**.
- Full solution build: 0 errors, 220 warnings baseline preserved,
  0 new BCO001.
- Repo memory `/memories/repo/pre-filmone-ladder.md` updated with
  N10 SHIPPED block; "next reserved trigger" advanced to
  `brother proceed n11 bpf`.

## Honest "NOT done" (Law 18 — must be in verdict)

- No real procedural geometry generator — `GeometryGeneratorHash`
  is Blake2b over deterministic motif bytes. The replay contract
  is honest; the geometry is a placeholder.
- No HDRI / shader / audio loading — `WorldSoulManifest` is a
  bare signed schema record, not a bundle on disk.
- 12 outer loka IDs only — per-loka fixture manifests
  (Vrindavan rasa weights, HDRI references, etc.) are brother's
  authoring work, deferred.
- No PCDU CharacterSoulManifest wiring — `ParentSoulRef` is a
  raw string from `ResonanceState.SoulId`. Full character-soul
  signing arrives with PCDU integration (later rung).
- No `antaranga_descent` permission handshake (a second character
  entering another's Antaranga). v0 is single-soul Antaranga only.
- No physics-overrides surface (`gravity_g`, `time_scale`,
  `object_persistence_seconds`). Deferred — physics belongs to
  CPBR which is its own primitive.
- Phase 28 axis-flip unification with `BrfState` is explicitly
  out-of-scope. v0 is the substrate the unification will later
  collapse onto.
- No A-1 / A-2 viewer-study gates (those require renders +
  60 viewers). v0 gates the determinism + refusal-ledger axes
  only.

## Reserved next trigger (NEVER fire unless Brother says verbatim)

`brother proceed n11 bpf` (N11 = BE-2 Bharat Pixel Format).

## Verdict template

```
N10 SHIPPED — Antaranga 13th-loka + soul-affinity refusal ledger (v0).
Files:  <links>
Gate:   12/12 G-N10 green, env RUN_N10_LOCK=1.
Regression: PhaseU 39 + PhaseA 12 + N1..N10 = 10×12 → 377 total.
Build:  0 errors, 220 warnings, 0 BCO001 delta.
Honest "not done": no real procedural geometry (Blake2b motif
placeholder); no HDRI/shader/audio loading; 12 outer loka IDs
only with no fixture manifests; no PCDU CharacterSoulManifest
wiring (ParentSoulRef is raw string); no antaranga_descent
permission handshake; no physics-overrides surface; no Phase 28
axis-flip unification; no A-1/A-2 viewer-study gates.
Next reserved trigger: `brother proceed n11 bpf`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N10 — Antaranga 13th-loka + Soul-Affinity
- Substrate folder: `src/SharedLibrary/Intelligence/Antaranga/V1/World/`
- Lock-gate file: `tests/StackDiscipline/AntarangaLockGate.cs`
- Env flag: `RUN_N10_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
