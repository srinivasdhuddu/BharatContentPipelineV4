# MOTIF-BINDING RUNBOOK (P2.5)

**Ns:** `cinema.phase2.motif-binding`
**Schema:** `cinema.motif-binding.manifest.v1`
**Parent plan:** `/memories/repo/PHASE_2_SUBPLAN.md` (P2.5 row)
**Status:** Per-shot motif binding contract LOCKED. Audio
resolution + mix-down = P2.7 / P2.8.

---

## §1 — Per-story per-shot motif palette (13 rows)

Each row pins a deterministic motif id per shot, drawn from the
P1.10 canonical 8-motif vocabulary:
`anger.brass | calm.river | fear.tremor | grief.still |
hope.dawn | joy.bound | tension.coil | wonder.arc`.

| StoryId | Tier | Genre        | BaseMotif    | Per-shot motif sequence |
|---------|------|--------------|--------------|-------------------------|
| T01     | A    | news         | calm.river   | calm.river → calm.river → hope.dawn → calm.river → hope.dawn |
| T02     | A    | devotional   | hope.dawn    | hope.dawn → grief.still → hope.dawn → wonder.arc → hope.dawn |
| T03     | A    | motivational | joy.bound    | calm.river → hope.dawn → hope.dawn → joy.bound → joy.bound |
| T04     | B    | storytelling | wonder.arc   | calm.river → wonder.arc → hope.dawn → tension.coil → grief.still → hope.dawn → wonder.arc → joy.bound |
| T05     | B    | podcast      | calm.river   | calm.river ×3 → hope.dawn → wonder.arc → calm.river ×2 → hope.dawn → calm.river → hope.dawn |
| T06     | B    | history      | grief.still  | calm.river → grief.still → tension.coil → grief.still → hope.dawn → wonder.arc → grief.still → hope.dawn |
| T07     | C    | mythology    | wonder.arc   | wonder.arc → tension.coil → anger.brass → wonder.arc → hope.dawn |
| T08     | C    | kids         | joy.bound    | joy.bound → wonder.arc → joy.bound → hope.dawn → joy.bound |
| T09     | C    | explainer    | calm.river   | calm.river → hope.dawn → calm.river → wonder.arc → calm.river |
| T10     | C    | reflection   | grief.still  | calm.river → grief.still → grief.still → hope.dawn → grief.still |
| T11     | C    | festival     | joy.bound    | hope.dawn → joy.bound → joy.bound → wonder.arc → joy.bound |
| T12     | C    | folk         | hope.dawn    | calm.river → hope.dawn → joy.bound → hope.dawn → hope.dawn |
| T13     | C    | children     | joy.bound    | wonder.arc → joy.bound → hope.dawn → joy.bound → joy.bound |

**Shot count alignment:** Every row has `PerShotMotifIds.Length ==
StoryboardShotMatrix.For(storyId).ShotCount` (5, 8 or 10).

---

## §2 — Operator workflow

1. For each shot in P2.3 `StoryboardShotMatrix.For(storyId).CameraCycle`,
   call `StoryMotifBindingMatrix.Bind(storyId, shotIndex)` →
   `ShotMotifBinding` carrying the pinned motifId.
2. Pass the motifId to `IMotifAssetResolver.Resolve(motifId)`
   (P1.10 prod binding) to obtain the real audio file path + hash +
   duration + license.
3. (P2.7) Apply audio under the shot's video frames per the render
   pass. P2.5 does NOT touch audio bytes.
4. Sign the resulting per-output binding via
   `MotifBindingManifestReceiptSigner.Sign` (D=2753, E=17, N=3233
   for fixtures).

---

## §3 — Smoke probes

- `dotnet test --filter "FullyQualifiedName~IntegrationTests.MotifBinding.StoryMotifBindingMatrixTests"` → 40+ cases.
- T07 mythology probe: shot 2 (anger.brass) attests Krishna confronting Arjuna's despair.
- Every shot motif ∈ `MotifAssetManifest.CanonicalMotifIds` (P1.10 alignment lint).

---

## §4 — Wiring (upstream / downstream)

- **Upstream:** P2.3 `StoryboardShotMatrix` (shot count per story);
  P1.10 `MotifAssetManifest.CanonicalMotifIds` (motif vocabulary).
- **Downstream:** P2.7 real Blender render (audio overlay per shot
  via `IMotifAssetResolver`); P2.8 composer wires the per-shot
  binding into the prod publish path.

---

## §5 — Honest Deferrals (Vow-12)

1. **No audio resolution** in P2.5. `IMotifAssetResolver` is NOT
   invoked. The binding is the CONTRACT; resolution happens at
   P2.7.
2. **No mix / duck / fade** logic. P2.5 pins one motif per shot,
   nothing about transitions or volumes. Transition policy = P2.7
   render pass.
3. **One motif per shot.** Multi-motif layered cues (e.g.
   bass + percussion stack) are a future refinement; current pin
   is conservative single-motif.
4. **Pinned palette is conservative.** A future emotion-driven
   `MotifBrain`-style runtime selector can override these pins
   when proven safe; current pin is deterministic ground truth.
5. **Single nativity (Telugu).** Cross-nativity motif preferences
   (e.g. raga-aware palette for Carnatic) = Phase 5.
6. **T07 mythology uses `anger.brass`** for shot 2 (confrontation
   beat). If this turns out to be tonally wrong in human review
   (Phase 4), the pin will be revised then — pinned-but-revisable.

---

## §6 — Triggers (Charter Rule 3 — 2-phrase ritual)

- `brother proceed p2.5 motif binding`   (authorize — FIRED 2026-05-14)
- `brother lock p2.5 motif binding done` (ACK — awaiting)

Parent (only when P2.1..P2.12 all ACK'd):
`brother lock phase 2 cinema first done`
