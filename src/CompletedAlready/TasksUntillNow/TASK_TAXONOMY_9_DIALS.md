# TASK — 9-Dial Taxonomy · The Canonical CinemaOsRequest

| Field | Value |
|---|---|
| AIM ref | [`14_TAXONOMY_9_DIALS.md`](../../BharatCinemaOSAIM/14_TAXONOMY_9_DIALS.md), [`03_OUTPUT_MATRIX.md`](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md) |
| Where | `SharedLibrary.Intelligence.Cinema.V1` (supersedes the thin Stream-1 enum bullets) |
| Phase | B |
| % complete | **0 %** |
| Verdict | **NOT ACHIEVED** |
| Replaces | The 5-enum bullet list under [`TASK_STREAM_01_DATA_SUBSTRATE.md`](./TASK_STREAM_01_DATA_SUBSTRATE.md) — that task should be considered a **subset** of this one |

## Contract D-2 (locked)

> **The OS extends, never cuts.** Adding a dial value never removes a prior value. Dials are append-only. Tag a value `frozen` if it must not be used; never delete.

## The 9 dials

| # | Dial | Cardinality | Examples |
|---|---|---|---|
| 1 | **Genre** | 12 | Mythology, Devotional, Realist Drama, Comedy, Tragedy, Action, Romance, Suspense, Sci-Fi, Historical, Documentary, Folktale |
| 2 | **Audience** | 5 | Kids, Family, Teen, Adult, Senior |
| 3 | **Experience** | 6 | Linear, Reactive, Branching, Interactive, Live-Audience, Multiverse |
| 4 | **Format** | 31 | F0-F30 — see [`03_OUTPUT_MATRIX.md` §4](../../BharatCinemaOSAIM/03_OUTPUT_MATRIX.md) |
| 5 | **Duration** | 5 | Short (≤60s), Reel (1-3 min), Episode (3-22 min), Film (22-90 min), Long (≥90 min) |
| 6 | **Language** | 17 (≥) | The 17 nativity lanes |
| 7 | **Voice** | 44 (≥) | Voice families registered in `VoiceService` |
| 8 | **Channel** | 12 | YouTube-vertical, YouTube-horizontal, Reels, Shorts, OTT-pilot, Theatrical, Podcast-visualiser, Festival, Educational, Internal-only, ART-installation, Reserved |
| 9 | **Cultural Lane** | open | Carnatic, Hindustani, Bhakti, Folk, etc. per-nativity overlays — registered, signed, never silently removed |

## The signed request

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

## Acceptance criteria

- All 9 dial enums typed (`GenreId`, `AudienceId`, `ExperienceId`, `FormatId`, `DurationId`, `NativityLane`, `VoiceFamilyId`, `ChannelId`, `CulturalLaneId`) — each append-only via amendment policy.
- `CinemaOsRequest` sealed record, primary-ctor, signed with RSA fixture triple.
- Canonical-JSON serialisation stable under lexicographic key order.
- T1-T13 legacy mapping preserved (see migration table in `14_TAXONOMY_9_DIALS.md`).
- Append-only enforcement: a test must fail the build if an enum value is renamed or removed.

## Falsifying gate

For any two requests differing in **exactly one** dial, the `PerformancePlan` produced by UPC must differ in **at least one** signed downstream field. **Proof that no dial is decorative.**

## Cross-stream coupling

- Unblocks: Stream 2 (UPC compile), Stream 8 (PolicyKernel resolves by dial intersection, not tree pruning), all per-format render paths.
- Hard-constraint examples the policy must encode: `Audience=Kids` forbids `Genre=Tragedy ∧ certain VFX intensities`; `Channel=Theatrical` forbids `Duration=Short`.

## Why orthogonal dials, not a hierarchy

A hierarchical tree forces premature decisions ("is this mythology or devotional?"). 9 orthogonal dials let a beat exist as *Mythology × Family × Linear × F4 × Episode × Telugu × Krishna-family × OTT-pilot × Carnatic* without ambiguity, and let the policy kernel resolve hard constraints by **dial intersection**, not by tree pruning.
