# 18 — Taxonomy Lock · The 9 Cinema Dials + Contract D-2 + Extension Techniques + θ_leave

> **Lock status:** LOCKED 2026-05-21 by brother in conversation with parent.
> **Supersedes:** [../CompletedAlready/SIL_Research/09_THE_THIRTEEN_CATEGORIES.md](../CompletedAlready/SIL_Research/09_THE_THIRTEEN_CATEGORIES.md) (archival 2026-05-22; T1..T13 framing is **deprecated** as a source of truth).
> **Kernel version tag this lock writes:** `sil-2026-05.E5-5.v0`.
> **Reason-trace root:** `cinema.dial.<name>` for tags · `VL.cog.sil.axis.<name>` for telemetry.
> **Canonical word for an orthogonal closed set:** **Dial** (not "Layer", not "Axis", not "Facet"). Decided in this session.

---

## Why this file exists

The old `StoryCategory` enum at [src/SharedLibrary/Intelligence/Cinema/V1/StoryCategory.cs](../SharedLibrary/Intelligence/Cinema/V1/StoryCategory.cs) collapsed five different axes into one dial (T1..T13). Brother diagnosed it:

> *"T1..T13 all are wrong thats i come up with like Full Cinema OS Taxonomy"*

This file replaces that single-dial soup with **nine orthogonal closed-set dials**. A piece of content is now fully addressed by a composite tag:

```
Mythology.Family.Documentary.F14.H1.te.f.01.YouTube.te.AP_TG
   |       |       |        |   |  |  |  |    |       |
  Genre Audience Exp.    Format Dur Lang Voice Channel CulturalLane
```

---

## The 9 dials

| # | Dial Ns | Closed count | Owning surface |
|---|---|---|---|
| 1 | `cinema.dial.genre` | 12 | new — SIL Taxonomy |
| 2 | `cinema.dial.audience` | 5 | new — SIL Taxonomy |
| 3 | `cinema.dial.experience` | 6 | new — SIL Taxonomy |
| 4 | `cinema.dial.format` | 31 (F0..F30) | **reuse shipped** substrate |
| 5 | `cinema.dial.duration` | 5 | new — SIL Taxonomy |
| 6 | `cinema.dial.language` | 11 (Sarvam set) | new — SIL Taxonomy |
| 7 | `cinema.dial.voice` | 44 (lang × gender × idx) | new — SIL Taxonomy |
| 8 | `cinema.dial.channel` | 12 (starter; brother may amend) | new — SIL Taxonomy |
| 9 | `cinema.dial.cultural_lane` | open set, `(lang, region)` pairs | new — SIL Taxonomy (full closed list deferred to [../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md](../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md) — archival) |

### Dial 1 — `cinema.dial.genre`  (12, closed)

```
Mythology, Devotional, Moral, Historical, Fantasy, SciFi,
Adventure, Romance, Thriller, Comedy, Biography, Educational
```

Tag format: `G.<Name>` e.g. `G.Mythology`.

### Dial 2 — `cinema.dial.audience`  (5, closed)

```
Kids     (0–12)
Youth    (13–24)
Adults   (25–59)
Elders   (60+)
Family   (mixed-age lane, not an age band)
```

Tag format: `A.<Name>`. Maps onto shipped `PolicyKernel` 3-bucket policy as:
- `Kids → KidsPolicy`
- `Devotional content + Elders|Family → DevotionalPolicy`
- everything else → `AdultPolicy`

Mapping table is owned by `SilTaxonomy.PolicyBucket.Resolve(genre, audience)` (to be authored in Phase E5.5 stage 1).

### Dial 3 — `cinema.dial.experience`  (6, closed)

```
Podcast, Explainer, Documentary, Interactive, Meditation, News
```

Tag format: `X.<Name>`.

### Dial 4 — `cinema.dial.format`  (31, closed, REUSED)

`F0..F30` — the existing shipped format set, **promoted from substrate detail to a first-class dial**. No new enum is created; the SIL taxonomy depends on the shipped enum. V4 four-format gate continues to validate that any composite tag resolves to a producible F-id.

Tag format: `F<NN>` e.g. `F14`.

### Dial 5 — `cinema.dial.duration`  (5, closed)

```
Short   ≤180s           # per YouTube Shorts spec as of 2026-05
M30     ≈30 min
H1      ≈1 hour
H2      ≈2 hours
H3      ≈3 hours        # HARD CEILING — no story may exceed
```

Tag format: `Short` / `M30` / `H1` / `H2` / `H3`.

Companion field on the manifest: `cinema.dial.duration.policy_version = "yt-shorts-2026-05"`. When YouTube changes the Shorts rule we bump this string; the dial itself does not change.

#### Contract D-2 (Audience-Locked Extension) — LOCKED

> `actual_render_duration_s >= declared_duration_s`. The OS **never cuts**. When the declared duration exceeds what the script alone produces, the SIL engines do not pad — they **invent additional cinematic substance** whose sole acceptance test is: the audience's predicted leave-probability at every second `t` stays below `θ_leave` for the active `(genre, audience)` pair.

Failure reasons:
- `cinema.dial.duration|contract-d2|underrun:<actual>:<declared>` — produced too short.
- `cinema.dial.duration|contract-d2|filler-detected:<segment>:<leave_risk>` — a generated extension segment has a second where leave-prob crosses `θ_leave`.

### Dial 6 — `cinema.dial.language`  (11, closed)

Sarvam-supported primary languages:

```
en   English
hi   Hindi
bn   Bengali
ta   Tamil
te   Telugu
mr   Marathi
gu   Gujarati
kn   Kannada
ml   Malayalam
pa   Punjabi
or   Odia
```

Tag format: ISO-639-1 two-letter lower-case. **One primary language per production run.** Fan-out to additional languages is a downstream derivative authored under [../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md](../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md) (archival). Never simultaneous in the kernel.

### Dial 7 — `cinema.dial.voice`  (44, closed)

Per language: `2 male + 2 female = 4 voices`. Total `11 × 4 = 44`.

Tag format: `<lang>.<gender>.<idx>` where gender ∈ `{m, f}` and idx ∈ `{01, 02}`. Examples:

```
te.f.01     Telugu female voice 1
en.m.02     English male voice 2
hi.f.01     Hindi female voice 1
```

The 44 slots are bound to Sarvam's actual published voice set; the binding table is `SilTaxonomy.VoicePack` (to be authored in Phase E5.5 stage 1, will load from a signed JSON manifest).

### Dial 8 — `cinema.dial.channel`  (12, STARTER set — brother to amend)

Where the rendered output is **shipped to** (different from format/length):

```
YouTube, YouTubeShorts, Instagram, InstagramReels, Facebook,
X, TikTok, Theater, OTT, VR_Headset, AudioApp, Web
```

Tag format: enum name verbatim. Note: brother said *"proceed; we will see if required anything changed later"* — this is the starter set, may be amended in a future taxonomy bump.

### Dial 9 — `cinema.dial.cultural_lane`  (open set, structured)

Tag format: `<lang>.<region_code>` where region_code is a closed ISO-3166-2-ish anchor. Examples brother gave:

```
en.US         English / United States
en.IN         English / India
te.AP_TG      Telugu  / Andhra Pradesh + Telangana
ta.TN         Tamil   / Tamil Nadu
ta.LK         Tamil   / Sri Lanka
bn.IN_WB      Bengali / West Bengal
bn.BD         Bengali / Bangladesh
hi.IN_North   Hindi   / North India belt
```

The full closed enumeration of cultural lanes is **deferred** to [../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md](../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md) (archival). Until that file opens, the kernel accepts a cultural_lane only if it matches the regex `^[a-z]{2}\.[A-Z][A-Z0-9_]*$` and the language prefix is in Dial 6.

---

## The composite tag (`CinemaTag`)

A piece of content carries one `CinemaTag` record:

```csharp
public sealed record CinemaTag(
    Genre         Genre,
    Audience      Audience,
    Experience    Experience,
    FormatId      Format,         // F0..F30 reused
    Duration      Duration,
    LanguageCode  Language,
    VoiceSlot     Voice,
    Channel       Channel,
    CulturalLane  Lane
);
```

Serialized canonical form (dot-separated, fixed order):

```
G.<Genre>.A.<Audience>.X.<Experience>.F<NN>.<Duration>.<lang>.<voice>.<Channel>.<lane>
```

Example:

```
G.Mythology.A.Family.X.Documentary.F14.H1.te.te.f.01.YouTube.te.AP_TG
```

`CinemaTag` is signed via `RecipeSigner` (D=2753, E=17, N=3233 fixture) and Blake2b-256 hashed for manifest inclusion. Fixed UTC for fixtures: `2026-05-04T12:00:00Z`.

---

## The 8 licensed extension techniques (closed)

Each technique is a named, signed, reason-traced segment generator owned by exactly one SIL engine. The **only** way the OS may extend a story to meet declared duration is by emitting segments tagged with one of these eight.

| # | Technique tag | Owning engine | What it does | Engagement axis it must lift |
|---|---|---|---|---|
| 1 | `ext.silence_window` | Soul Rhythm | A held beat — breath, gaze, environment hum — used as gravitational pause | RhythmLock + Anticipation |
| 2 | `ext.tempo_bend` | Soul Rhythm | Time-warp slowdown / accel of an existing beat (not a freeze) | MotionSatisfaction |
| 3 | `ext.parallel_thread` | Director | Cuts to an invented sibling scene in a different location/time but same emotional arc | Curiosity |
| 4 | `ext.interior_pov` | Attention Physics | Drops camera inside a character's perception (memory, dream, somatic) | CognitiveLoad (managed dip) |
| 5 | `ext.symbolic_motif_unfold` | Symbolic VFX | Unfolds an existing svl-v23 token into a 30–90s symbolic sequence with no dialogue | Reward + Anticipation |
| 6 | `ext.world_breath` | World / Environment | The world itself becomes the actor — wind shifts, fog rises, light bends | Curiosity + MotionSatisfaction |
| 7 | `ext.character_revelation` | Character | Invents a previously-unseen facet of a known character; must be retro-consistent | Reward + CognitiveLoad |
| 8 | `ext.audience_mirror` | Attention Physics | A scene whose composition mirrors the predicted audience emotional state at that second | Anticipation + Reward |

### Forbidden by name (kernel rejects with `filler-detected`)

- Recaps of what was just shown
- "Previously on" montages
- Slow-motion of an already-shown shot
- Static title cards
- Black holds longer than 800 ms unless flagged `ext.silence_window` with reason
- B-roll cutaways with no narrative function

### Kernel-level acceptance gate

Every extension segment carries this signed claim, included in the `DirectionPlan`:

```jsonc
{
  "technique": "ext.<one_of_8>",
  "start_s": 1280,
  "end_s": 1370,
  "predicted_leave_prob_curve": [/* per-second floats; must stay < θ_leave */],
  "engagement_axis_uplift": { "Anticipation": 0.04 },
  "counterfactual": "if this segment were absent, leave_prob at t=end_s would be 0.18",
  "signature": "<RecipeSigner output, D=2753 E=17 N=3233>"
}
```

Verification rejects:
- Unsigned claim
- `technique` not in the 8
- Any second of `predicted_leave_prob_curve` >= `θ_leave`
- `engagement_axis_uplift` <= 0 on the technique's declared axis
- Missing `counterfactual`

---

## `θ_leave` — per-second audience-leave-probability ceiling

> **`θ_leave`** = the maximum probability, at any single second of the video, that the audience walks away.
> Range `[0, 1]`. Lower = stricter. Computed by the shipped `EngagementKernel` from its 6 axes using LCG-deterministic salts (0x4E/52/43/4D/4C/59).

Signed constant table `θ_leave_v1` (locked this session). Kernel version: `sil-2026-05.E5-5.v0`.

### Base table by genre

| Genre | `θ_leave` ceiling | Rationale |
|---|---|---|
| Devotional | 0.02 | Discipline of bhakti rhythm — near-zero tolerance |
| Mythology | 0.04 | Sacred + dramatic |
| Moral | 0.05 | Standard discipline |
| Historical | 0.06 | Slow pacing inherent |
| Biography | 0.06 | Same |
| Educational | 0.07 | Tolerates explanation density |
| Romance | 0.07 | Standard |
| Comedy | 0.08 | Punchline gaps tolerable |
| Adventure | 0.10 | Action breath cycles |
| Fantasy | 0.10 | World-build tolerance |
| SciFi | 0.10 | Concept-load tolerance |
| Thriller | 0.12 | Brief tension spikes allowed |

### Audience multiplier (applied on top)

| Audience | Multiplier | Effect |
|---|---|---|
| Kids | × 0.5 | Strictest |
| Elders | × 0.7 | Stricter |
| Family | × 0.6 | Stricter (mixed-age compromise) |
| Youth | × 1.0 | Base |
| Adults | × 1.0 | Base |

### Effective ceiling

```
θ_leave_effective = θ_leave_base[genre] × multiplier[audience]
```

Worked examples:
- `Devotional + Kids` → `0.02 × 0.5 = 0.01`  (1% per second tolerated)
- `Thriller + Adults` → `0.12 × 1.0 = 0.12` (12% per second tolerated)
- `Mythology + Family` → `0.04 × 0.6 = 0.024`
- `Comedy + Youth` → `0.08 × 1.0 = 0.08`

### Future tuning

Any change to the table bumps `kernel_version` (e.g. `sil-2026-05.E5-5.v1`) and re-signs. Old plans remain replayable against their original `θ_leave_v1`.

---

## How the old `StoryCategory.cs` survives without breaking shipped code

Charter Rule 1 says the shipped runtime is frozen. The enum at [src/SharedLibrary/Intelligence/Cinema/V1/StoryCategory.cs](../SharedLibrary/Intelligence/Cinema/V1/StoryCategory.cs) is referenced by `PolicyKernel`, telemetry, and ~30 green tests. We cannot rename or delete it.

Lock-compliant plan:

1. **Keep the enum compiling.** No edits to the enum body.
2. **Mark it `[Obsolete]`** pointing at this file. New code may not use `StoryCategory` directly.
3. **Add a derived view.** `SilTaxonomy.LegacyStoryCategory.From(CinemaTag tag) → StoryCategory` produces the closest legacy T-value for any composite tag, so shipped tests keep passing.
4. **All new SIL code** (DirectionPlan, ExtensionClaim, the 6 engines, the OWN3D substrate bridge) speaks only `CinemaTag`, never `StoryCategory`.

This is **not** done yet. It happens in Phase E5.5 stage 1 after the implementation trigger `brother proceed real cinema os`.

---

## Reserved neighbour specs (open later on brother's word)

- [19_OS_AS_EDITOR_ROLE.md](19_OS_AS_EDITOR_ROLE.md) — OS as its own first audience; proposes cut/extend/reinvent to user; **never** auto-applies; **never** proposes a cut that violates Contract D-2.
- [../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md](../CompletedAlready/SIL_Research/20_TRANSLATION_FANOUT.md) (archival) — one primary language → user-approved fan-out to N target languages; per-language cost + voice re-cast + cultural_lane re-anchor + signed translation manifest.

---

## Vow 12 honesty: what is NOT done by this file

- No code is written. `StoryCategory.cs` is untouched.
- No edits to engines 1–6 specs ([03..08](../CompletedAlready/SIL_Research/03_ENGINE_1_EMOTIONAL_TOPOLOGY.md), archival). Their kernel descriptions remain valid; only the dial labels they consume are now precisely defined here.
- No edits to shipped runtime. Charter Rule 1 honoured.
- The 12 genres, 8 extension techniques, θ_leave table, and channel starter set were all **brother-approved verbatim** in this session. Anything brother amends later bumps `sil-2026-05.E5-5.vN`.

— end taxonomy lock —
