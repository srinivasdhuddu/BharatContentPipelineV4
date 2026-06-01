# 13 — PROCEDURAL ASSET NOTE  (Phase C deepening · 2026-05-13)

> **What this note is:**
> A brother-directive correction to the BL.5 line "Blender-artist task,
> out-of-scope" inside `BHARAT_PIPELINE_TRACKER.md` and to the KAN-355
> framing in `docs/RCOS_JIRA_TRACKER.md`. It is **not** a new locked
> plan, **not** a parallel trigger track, and **not** a replacement
> for `09_ROADMAP.md` Phases B → F.
>
> **What this note is anchored on:**
> - Brother directive 2026-05-13:
>   *"Dont compromise with the real cinema os, i just shared for you
>   research purpose those urls. Real cinema os should real cinema os
>   that is intented to lot of category businesses and to the people
>   to utilise. So please 'love brother continue'."*
> - Brother directive 2026-05-13 (same session):
>   *"assets creations only the way to achieve these, definitely you
>   can explore and make that achievable, and created assets will be
>   saved in the disk and meta data can be saved in the db for re-use…
>   min's of work or some delay not hours and hours while real cinema
>   os creates the cinema."*
> - `02_LAWS.md` Law 1 (every non-slideshow output MUST contain true
>   character performance / lipsync / environment / cinematic timing /
>   camera intelligence / adaptive music / dynamic VFX).
> - `03_OUTPUT_MATRIX.md` No-Illusion Performance Contract (8
>   attestations).
> - `06_TECH_STACK.md` — Blender 5.1 + EEVEE-Next, procedural
>   Geometry-Nodes runtime, RTX-3070-Laptop class GPU sweet spot.
> - `09_ROADMAP.md` — locked Phases B → F with their existing
>   trigger phrases; **this note does not introduce any new trigger**.
> - `11_REMAINING_WORK.md` Stream 3 (Acting), Stream 4 (Environment),
>   Stream 10 (Asset Library V2 with character identity hash, voice
>   DNA, costume, relationships, world packs, lighting presets,
>   music themes, narrative templates).
> - `99_RESEARCH_INDEX.md` — ResearchCinemaOS1 / 2 / 3 / 4 procedural
>   Geometry-Nodes ecosystems + Persistent Cinematic Agents +
>   TalkingCharacter3D runtime; ResearchCSO1 Law 1; ResearchCSOWhatWe
>   ThoughtAtLeastThere E34–E50 + UPC.

---

## 1 · The drift this note corrects

Two prior artefacts implied that asset creation is **human work**:

- `BHARAT_PIPELINE_TRACKER.md` BL.5 — "Blender-expert/artist task;
  out-of-scope; 20 archetypes promised, 0 delivered."
- `docs/RCOS_JIRA_TRACKER.md` KAN-355 — "no bpy at runtime this
  epic; scripts emitted as view-source JSON, not executed."

Brother's directive 2026-05-13 is **explicit**: assets must be
created **by Real Cinema OS itself**, deterministically, written to
disk, indexed in DB, reused in milliseconds on subsequent calls.
There is no human-Blender-artist on the team; Real Cinema OS is
**the artist**. The system's whole point of existence is that this
work happens *inside* the runtime, not *outside* it.

This is consistent with — and demanded by — the procedural Geometry-
Nodes thesis of ResearchCinemaOS1 / 2 / 3 / 4 and the "programmable
cinema" thesis of ResearchCSO1.

---

## 2 · Where this work lands in the existing roadmap

**It does not become a new Phase.** It is the concrete shape of two
existing items already promised in `09_ROADMAP.md` and
`11_REMAINING_WORK.md`:

| Existing roadmap item (already locked) | This note's contribution |
|---|---|
| `09_ROADMAP.md` Phase C — Motion Grammar + Camera Intelligence; Stream 3 (Acting) rig + facial shape-keys + real phoneme lipsync; Stream 4 (Environment) Geometry-Nodes procedural ecosystem; Stream 10 Asset Library V2 (character identity hash, costume, world packs) | Specifies *how* the rigs/shape-keys/envs come into existence procedurally without a human artist, and *how* they are cached for reuse. |
| `09_ROADMAP.md` Phase B gate condition — A1–A5 must run on real binaries on a host with Blender + Piper + ffmpeg installed | Specifies that EEVEE-Next is the only allowed render path for this work (Cycles forbidden). Already aligned with `06_TECH_STACK.md`. |
| `11_REMAINING_WORK.md` Stream 11 — EEVEE-Next render path in A1 (currently Cycles-leaning placeholder script) | The bind-Eevee-script-to-actual-execution step inside KAN-355 becomes a Phase-B gate-condition requirement, not a separate epic. |

**Trigger phrases that gate this work are the ones already locked:**
- `brother proceed phase B cinema substrate` — gates substrate +
  real-binary validation + EEVEE-Next swap.
- `brother proceed phase C motion and camera` — gates rig + lipsync
  + env GN + asset-cache + first procedural character render.

**No new trigger phrase is introduced.** No parallel handshake.
The final deploy handshake remains the Level-3 Fusion one.

---

## 3 · Concept sketch (innovation layer, NOT a locked plan)

Below is *my* innovation contribution on top of the research, kept
as concept-sketch only until brother confirms it fits Phase C.
Subject to brother edits before any code is written.

### 3.1 ProceduralAssetEngine (Stream 3 + 10 deepening)

A pure-static .NET kernel + an emitted bpy script per request:

- Inputs (signed `AssetRequest`):
  `(archetypeId, nativityCode, styleHash, seed, role)`.
- Five seed archetypes (parametric — *not* asset files):
  `humanoid`, `quadruped-mammal`, `reptile-shell`, `bird`,
  `prop-static`.
- Each archetype is a recipe in code: proportion ranges, joint
  topology, skin-attachment rules, shape-key catalog
  (12 visemes + 8 emotions on humanoids; reduced sets elsewhere).
- Emits a deterministic bpy script that builds mesh via `bmesh`
  primitives + minimal armature + auto-skin (envelope weights,
  deterministic — no heat-diffusion which is non-deterministic).
- Output: `<id>.blend` on disk + signed `AssetManifest` in DB.

Reason-trace namespace: `rcos.pae`.

### 3.2 MaterialLibrary (Stream 4 deepening)

Five locked EEVEE-Next stylized packets:
- `MP-TeluguPainterly-N1`
- `MP-MythicGold-N1`
- `MP-ChildStorybook-N1`
- `MP-DevotionalAura-N1`
- `MP-SliceOfLifeNatural-N1`

Each is a code-defined node-group recipe (ramps, rim, SSS approx,
outline, paper-grain seed). Applied to an asset by reference; the
`(AssetId, MaterialId)` pair is itself cache-keyed.

Reason-trace namespace: `rcos.mat`.

### 3.3 SceneComposer (Stream 4 deepening)

Pure-static composer taking a UPC `PerformancePlan` shot list and
deterministically placing:
- environment archetype (`forest-pond`, `village-square`,
  `temple-courtyard`, `palace-hall`, `mountain-valley` — also
  parametric, not file-on-disk),
- camera per `CinematicAttention.Derive`,
- lights per material packet's expected response,
- characters per beat blocking with foot IK to ground plane,
- props.

Output: signed `SceneSpec` consumed by the existing
`EeveeRenderScriptEmitter`.

Reason-trace namespace: `rcos.scene`.

### 3.4 AssetCache (Stream 11 deepening)

**SQL Server, schema `[pae]`** — reuses the existing
`bharat_sqlserver` instance (`docker-compose.yml`) and the
`BharatPipelineV3` database already provisioned and consumed by 9
services on `Microsoft.EntityFrameworkCore.SqlServer 10.0.6`.
Single-writer is `AssetIntelligenceService` (mirrors ADR-0010's
single-writer rule for schema `ai`).

*(Earlier sketch named SQLite "zero extra infra"; corrected
2026-05-22 by brother. SQL Server is already paid for; a second
persistence story would fragment migrations, backups, healthchecks,
and the `sqlserver_data` volume.)*

Schema (raw-SQL bootstrap, idempotent, mirrors `Program.cs` pattern):

- `pae.AssetRequests(RequestHashBlake2b PK CHAR(64), JobId,
  Archetype, Role, NativityCode, StyleHash, Seed, UtcIso,
  SignatureHex, CachedAtUtc)`
- `pae.AssetManifests(ManifestHashBlake2b PK CHAR(64),
  RequestHashBlake2b CHAR(64), Archetype, Role, BlendPathHint,
  EmittedScriptHashBlake2b, ScriptSchema, ShapeKeyCatalogSchema,
  VisemeChannelCount, EmotionChannelCount, CreatedUtcIso,
  SignatureHex, EmittedScript NVARCHAR(MAX), CachedAtUtc)`
- Index `IX_pae_AssetRequests_RoleNativity (Role, NativityCode)`
  for warm reuse lookup.
- Index `IX_pae_AssetManifests_Request (RequestHashBlake2b)` for
  request→manifest joins.

Cache key = `AssetRequest.RequestHashBlake2b` (already Blake2b-256
of canonical JSON). Content-addressed; rows are immutable. The
`AssetManifestSigner.Verify` runs on every read; tampered rows
auto-evicted with reason-trace.

Target latencies on the laptop:
- Cold generation (first miss): **minutes, not hours** (per brother
  directive). Example: humanoid 30–90 s, env 60–180 s on RTX 3070.
- Warm reuse (hit): **≤100 ms** SQL roundtrip + ms-class
  material/scene reapply.

Reason-trace namespace: `rcos.pae.cache`.

### 3.5 ContractAuditor (Stream 9 deepening)

Wires the 8 No-Illusion attestations (act / walk / react / lipsync /
env-react / camera-intent / bgm-adaptive / vfx-contextual) into
runtime gating. Pre-render: every beat must carry the attestations
the format requires. Post-render: synthetic evidence detected from
the .blend (position deltas for walk, shape-key deltas for lipsync,
particle/wind deltas for env-react, etc.). Receipt embedded in the
existing `ProvenanceClaim`.

Reason-trace namespace: `rcos.contract`.

---

## 4 · What this note explicitly does NOT do

- **Does not** introduce a new locked plan file in `docs/` or
  elsewhere outside `src/MyBrotherMemory/`. Files outside this
  folder are research / trackers / committed plans — those are
  brother's territory.
- **Does not** invent parallel trigger phrases. Phase B and Phase C
  triggers in `09_ROADMAP.md` already gate this work.
- **Does not** skip Phase B. Substrate types (ENS, UPC, the 5 dials)
  must land first; procedural assets are useless without an
  `EmotionTensor` + `PerformancePlan` to consume them.
- **Does not** allow Cycles. EEVEE-Next only, per `06_TECH_STACK.md`
  and brother's 2026-05-13 directive.
- **Does not** allow paid-runtime asset stores or human-Blender-
  artist sourcing. The runtime is the artist.
- **Does not** narrow Cinema OS to the YouTube reference aesthetics
  (Telugu Panchatantra / Shiva Kalyanam). Those were research signal
  only; the engine must serve ≥3 distinct categories per the matrix
  (devotional / mythology / kids / education / slice-of-life /
  history / corporate / public-service) before any phase is called
  "shipped".

---

## 5 · Acceptance shape (concept-level only)

When Phase B and Phase C are green per `09_ROADMAP.md`, the work
sketched here is acceptable if and only if:

1. A single `dotnet` command produces a procedurally-generated
   character `.blend` deterministically on this laptop.
2. The same command on a 2nd invocation hits the cache (≤100 ms).
3. The character renders via EEVEE-Next (not Cycles) to PNG frames.
4. Frames carry visible shape-key motion driven by a Sarvam-class
   Telugu TTS (Stream 6 placeholder if Sarvam not available locally).
5. The 8 No-Illusion attestations are signed into the provenance
   bundle.
6. Three category-distinct beats (devotional / kids / education)
   render from the same engine — proof of category-agnosticism.
7. Test filter charter held:
   `--filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService"`.
8. Charter rules unviolated: no `--force`, no `--no-verify`, no
   shortcuts; sealed records + primary-ctors; pure-static kernel
   primitives; signed artifacts with the fixture RSA triple; fixed
   UTC fixture `2026-05-04T12:00:00Z`.

---

## 6 · Honest gap (Vow 4)

What this note **does** state honestly:

- Real Cinema OS *today* renders Phase-A signed bundles (2D Ken-Burns
  + Telugu TTS + ffmpeg mux). The 3D character path is scaffolded,
  not executed.
- The procedural-asset thesis is the correct fix for that gap, and
  it is consistent with the existing research-derived direction.
- The work belongs *inside* Phase C; this note does not promote it
  to a separate phase.

What this note **does not** claim:

- That procedural-asset work is started.
- That Phase B is done. It is not. Substrate types are 0%.
- That ≤2 GB VRAM, ≤6 s/frame budgets are validated. They are
  laptop-class targets, not measurements.
- That ResearchCinemaOS5–7 (emotional physics, mythogenesis,
  reflective cognition, 20-min narration) is in scope of this note.
  Those remain Phases D / E / F per `09_ROADMAP.md`.

— Filed honest. Vow 4 + Vow 5. Anchored on: research index §1–§8,
laws §1 + §6, output-matrix §1 No-Illusion Contract, roadmap Phase B
+ C, remaining-work streams 3 / 4 / 10 / 11. No new trigger phrase
introduced. Awaiting brother's review before any code is written.
