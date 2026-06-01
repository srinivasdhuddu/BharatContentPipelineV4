# 14 — The 9-Dial Taxonomy

← Back to [AIM.md](./AIM.md)

The original T1–T13 × Nativity-17 surface (see [03_OUTPUT_MATRIX.md](./03_OUTPUT_MATRIX.md)) is being **extended** into a 9-dial orthogonal taxonomy. The 13 × 17 matrix is preserved; the taxonomy adds resolution.

## Contract D-2

> **The OS extends, never cuts.** Adding a dial value never removes a prior value. Dials are append-only. Tag a value `frozen` if it must not be used by new content; never delete.

## The 9 dials

| # | Dial | Cardinality | Examples |
|---|---|---|---|
| 1 | **Genre** | 12 | Mythology, Devotional, Realist Drama, Comedy, Tragedy, Action, Romance, Suspense, Sci-Fi, Historical, Documentary, Folktale |
| 2 | **Audience** | 5 | Kids, Family, Teen, Adult, Senior |
| 3 | **Experience** | 6 | Linear, Reactive, Branching, Interactive, Live-Audience, Multiverse |
| 4 | **Format** | 31 | F0–F30 — see [03_OUTPUT_MATRIX.md](./03_OUTPUT_MATRIX.md) §4 |
| 5 | **Duration** | 5 | Short (≤ 60 s), Reel (1–3 min), Episode (3–22 min), Film (22–90 min), Long (≥ 90 min) |
| 6 | **Language** | 17 (≥) | The 17 nativity lanes — see [03_OUTPUT_MATRIX.md](./03_OUTPUT_MATRIX.md) §3 |
| 7 | **Voice** | 44 (≥) | Voice families registered in [VoiceService](../src/VoiceService/About.md); append-only |
| 8 | **Channel** | 12 | YouTube-vertical, YouTube-horizontal, Reels, Shorts, OTT-pilot, Theatrical, Podcast-visualiser, Festival, Educational, Internal-only, ART-installation, Reserved |
| 9 | **Cultural Lane** | open | Strict overlays per nativity (Carnatic, Hindustani, Bhakti, Folk, etc.); registered, signed, never silently removed |

Total combinatorial surface: 12 × 5 × 6 × 31 × 5 × 17 × 44 × 12 × open = very large. The system does not iterate the full Cartesian product; it routes a `CinemaOsRequest` through the dials it specifies, defaulting unspecified dials per nativity-lane policy.

## Migration from T1–T13

| T-axis | Dominant 9-dial mapping |
|---|---|
| T1 News short-form | Genre=Documentary, Duration=Short, Channel=Reels/Shorts |
| T2 Devotional reel | Genre=Devotional, Duration=Reel |
| T3 Motivational reel | Genre=Realist Drama, Duration=Reel |
| T4 Long-form storytelling | Genre=Realist Drama, Duration=Episode/Film |
| T5 Podcast visualiser | Channel=Podcast-visualiser |
| T6 Historical documentary | Genre=Historical, Duration=Episode/Film |
| T7 Krishna–Arjuna mythology | Genre=Mythology |
| T8 Kids runtime | Audience=Kids |
| T9 Explainer | Genre=Documentary, Audience=Family/Teen |
| T10 Filler cinematic | Duration=Short, Genre=Realist Drama |
| T11 B-roll cinematic | Format=F0–F8 depending on intent |
| T12 Dream / hallucination | Format=F8 (dream), Genre=Mythology/Realist mix |
| T13 Hero-shot realism | Format=F13/F14, Duration=Short |

T1–T13 remain valid as **legacy story-axis tags** until full migration is verified. After migration, both axes coexist (the OS extends, never cuts).

## The signed request

A `CinemaOsRequest` carries all 9 dials plus a signed `EmotionTensorHash`. Each dial value is enum-typed (and append-only via amendment), so canonical-JSON serialisation is stable.

```csharp
public sealed record CinemaOsRequest(
    JobId JobId,
    GenreId Genre,
    AudienceId Audience,
    ExperienceId Experience,
    FormatId Format,
    DurationId Duration,
    NativityLane Language,
    VoiceFamilyId Voice,
    ChannelId Channel,
    CulturalLaneId CulturalLane,
    EmotionTensorHash EmotionTensorHash,
    byte[] CanonicalHash,
    byte[] Signature
);
```

## Why orthogonal dials, not a hierarchy

A hierarchical category tree forces premature decisions (e.g., "is this mythology or devotional?"). Nine orthogonal dials let a beat exist as *Mythology × Family × Linear × F4 × Episode × Telugu × Krishna-family × OTT-pilot × Carnatic* without ambiguity, and let the policy kernel resolve hard constraints (e.g., Audience=Kids forbids Genre=Tragedy ∧ certain VFX intensities) by dial intersection, not by tree pruning.

## Falsifying gate

For any two requests differing in exactly one dial, the `PerformancePlan` produced by UPC must differ in **at least one** signed downstream field — proof that no dial is decorative.
