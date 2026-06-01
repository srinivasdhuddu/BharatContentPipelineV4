# DustForTheCinemaOS — POC Quarantine

> "Dust" is what slipped past us — hard-coded characters, hard-coded stories,
> Tier-A/B/C scaffolding, T01..T13 fixed rows, slideshow fallbacks treated as
> cinema, FirstMovie pilot code wedged into `SharedLibrary` — every artefact
> that contaminated the **Universal Cinema OS PRODUCT** with POC concerns.
>
> Brother authorised this quarantine on 2026-05-30 with the words:
> *"use this path to keep the dust for this universal cinema os that you felt
>  slips multiple times and refactor the product and make it as world class as
>  went with the about analysis"*.

## Contract

This folder is **outside the .sln**. Nothing here is built by
`dotnet build BharatContentPipelineV3.slnx`. Nothing in `src/` may
reference anything here.

The contents are preserved with `git mv` so history is intact. They will
be the seed for a future, separately-planned `poc/` folder for user-
acceptance demos — but that planning conversation belongs to brother
(`pocs are not your tests its for user acceptance(ill discuss and plan
with you for user testing)`), and will only happen after the product is
100% built.

## Layout (will be filled as P-CLEAN stages execute)

```
DustForTheCinemaOS/
├── README.md                       (this file)
├── FirstMovie/                     (S3 — Krishna–Arjuna canonical pilot)
├── TierABLab/                      (S4 — TierA Lab producers)
├── TierABCRouter/                  (S5 — Tier-A/B/C routing/dispatcher)
├── T1ThroughT13Matrices/           (S6 — T01..T13 fixed rows)
├── CharacterBranches/              (S7 — character-name branching extracts)
├── Whitelists/                     (S8 — hard-coded keyword/character whitelists)
└── SlideshowFallback/              (S9 — slideshow/parallax fallback engines)
```

## Cross-reference

- Plan: `/memories/repo/P_CLEAN_SUBPLAN.md`
- Substitution-debt ledger: `/memories/repo/cinema-os-substitution-debt.md`
- Master vision: `BharatCinemaOSAIM/AIM.md`
- 9-dial taxonomy (the supersession lock): `BharatCinemaOSAIM/14_TAXONOMY_9_DIALS.md`
- Honest state: `BharatCinemaOSAIM/08_HONEST_STATE.md`
- Remaining work (12 streams): `BharatCinemaOSAIM/11_REMAINING_WORK.md`
