# FIRSTMOVIE QUARANTINE — LOCKED PLAN (Master Plan Row 3)

> **Charter Rule 1.** Locked plan **before** code. This file authors the
> entire Row-3 work surface. No deviation.
> **Trigger fired (verbatim):** `brother proceed firstmovie quarantine`
> on 2026-05-28.
> **Authority:** [`MASTER_LOCKED_PLAN_2026_05_23.md`](./MASTER_LOCKED_PLAN_2026_05_23.md)
> row 3 · [`TASK_ARCH_QUARANTINE_FIRSTMOVIE.md`](./TASK_ARCH_QUARANTINE_FIRSTMOVIE.md) ·
> Source MD: [`../CompletedAlready/02_ARCHITECTURAL_VERDICT.md`](../CompletedAlready/02_ARCHITECTURAL_VERDICT.md)
> (preserved verbatim, Law 15).

## 0. Why this exists

`02_ARCHITECTURAL_VERDICT.md` was authored 2026-05-21 after brother said:
*"First movie flopped → that's why I built child → don't flip back."*
The verdict split `src/` into **Half A — KEEP (working substrate)** and
**Half B — QUARANTINE (failed FirstMovie layer, 14 files)**. The
quarantine rule per Charter Law 15: **files stay on disk, build still
compiles, but no Bharat Cinema OS code calls into them.**

Between then and now (per `BrothersConversations.txt` Tier-C C3 work,
commit `0c7fdfe`), the FirstMovie surface **grew by 9 files**, not
shrank: new `IFirstMovieEeveeXvfbDispatcher`, `FirstMovieEeveeXvfbDispatcher`,
plus controllers and `FfmpegRunner` siblings. **Total today: 23 files**
across 4 projects.

This phase enforces the boundary at build-time and ships the
Director sibling skeleton — but does **not** rewrite the director's
behaviour. Director behaviour is its own phase (FMQ-B, separately
triggered after this phase seals green).

## 1. Five hard Charter alignments

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 3.** No `--force`, no `--no-verify`, no shortcut flags.
3. **Rule 12.** Truthful verdict. Phase ships the *boundary* + Director
   *skeleton*. It does **not** ship director behaviour, does **not**
   route any render through the new director, does **not** remove any
   FirstMovie call site that currently exists. Honest gap declared in §8.
4. **Law 15.** Additive only. Zero `FirstMovie*.cs` deleted, renamed,
   moved, or modified in this phase. The boundary is enforced on **new
   code** (the Director assembly), not retro-active on Half-A callers.
5. **Rule 13.** New substrate uses signed manifest. No forbidden literal
   added outside the registry. New namespace
   `SharedLibrary.Intelligence.Director.V1.Quarantine`.

## 2. Ground truth — 23 quarantined files (verified 2026-05-28)

```
AssetFactoryService\Controllers\FirstMovieKeyframeController.cs
AssetFactoryService\Services\FirstMovie\FirstMovieKeyframeService.cs
AssetFactoryService\Services\FirstMovie\FirstMovieReferenceFaces.cs
OrchestratorService\Controllers\FirstMovieController.cs
OrchestratorService\Services\FirstMovie\FfmpegRunner.cs
OrchestratorService\Services\FirstMovie\FirstMovieAcceptanceVerifier.cs
OrchestratorService\Services\FirstMovie\FirstMovieCinematic3DDispatcher.cs
OrchestratorService\Services\FirstMovie\FirstMovieEeveeXvfbDispatcher.cs
OrchestratorService\Services\FirstMovie\FirstMovieParallaxDispatcher.cs
OrchestratorService\Services\FirstMovie\FirstMovieProducer.cs
OrchestratorService\Services\FirstMovie\FirstMovieRenderer.cs
OrchestratorService\Services\FirstMovie\FirstMovieShotConcat.cs
OrchestratorService\Services\FirstMovie\IFfmpegRunner.cs
OrchestratorService\Services\FirstMovie\IFirstMovieCinematic3DDispatcher.cs
OrchestratorService\Services\FirstMovie\IFirstMovieEeveeXvfbDispatcher.cs
OrchestratorService\Services\FirstMovie\IFirstMovieParallaxDispatcher.cs
OrchestratorService\Services\FirstMovie\IFirstMovieTalkingCharacter3DDispatcher.cs
OrchestratorService\Services\FirstMovie\PhaseYTierGuard.cs
OrchestratorService\Services\FirstMovie\TalkingHeadIRBuilder.cs
SharedLibrary\FirstMovie\CanonicalScript.cs
SharedLibrary\FirstMovie\FirstMovieContracts.cs
VoiceService\Controllers\FirstMovieVoiceController.cs
VoiceService\Services\FirstMovieSpeakerPresets.cs
```

**File-count fact pinned by gate G-FMQ-3.**

## 3. Sub-steps (FMQ-A1..FMQ-A8)

Pattern mirrors Phase U's shipped pattern under `Cast/V1/Registry/`:
sealed records → signer → scanner → gate → lock-gate test.

- **FMQ-A1** `FirstMovieQuarantineEntry.cs` — sealed record per
  quarantined file: `(string RelativePath, string ProjectName, string
  SymbolKind, string EntryHashBlake2b, string SignatureHex)`.
  SchemaTag `cinema.fmq.entry.v1`. Ns `cinema.fmq.entry`.

- **FMQ-A2** `FirstMovieQuarantineManifest.cs` — sealed record
  `(Schema, int EntryCount, ImmutableArray<FirstMovieQuarantineEntry>
  Entries, string ManifestHashBlake2b, string SignatureHex)`.
  SchemaTag `cinema.fmq.manifest.v1`. Ns `cinema.fmq.manifest`. Refusals:
  entries-null, entries-empty, entry-count-mismatch, duplicate-path,
  unsorted-by-path.

- **FMQ-A3** `FirstMovieQuarantineManifestSigner.cs` — pure-static.
  Canonical JSON → Blake2b-256 → textbook RSA. Fixture triple D=2753
  E=17 N=3233. Fixed UTC `2026-05-04T12:00:00Z`. Mirrors
  `CharacterRegistrySigner` pattern under `Cast/V1/Registry/`.

- **FMQ-A4** `FirstMovieQuarantineScanner.cs` — pure-static.
  `Scan(assemblyPath) → ImmutableArray<string>` returning fully-qualified
  type names referenced by the assembly whose declaring assembly is one
  of the 5 FirstMovie-bearing assemblies AND whose namespace contains
  `.FirstMovie`. Uses `System.Reflection.Metadata` (no runtime load).
  Ns `cinema.fmq.scanner`.

- **FMQ-A5** `FirstMovieQuarantineRefusal.cs` — sealed record
  `(Schema, string ScannedAssembly, string OffendingTypeFqn,
  string RefusalReason, string RecordHashBlake2b, string SignatureHex)`.
  SchemaTag `cinema.fmq.refusal.v1`. Ns `cinema.fmq.refusal`.

- **FMQ-A6** `FirstMovieQuarantineGate.cs` — pure-static.
  `Verify(signedManifest, scannedAssemblyPath, seed)` → unsigned
  `FirstMovieQuarantineReport (Schema, ScannedAssembly, int
  OffenderCount, ImmutableArray<string> Offenders, bool Pass,
  ReportHashBlake2b, SignatureHex)`. Ns `cinema.fmq.gate`. FamilyNs
  `cinema.fmq`. Pass = (OffenderCount == 0). Refusals: manifest-unsigned,
  manifest-tampered, assembly-path-empty, assembly-not-found.

- **FMQ-A7** `src/BharatCinemaOSDirector/BharatCinemaOSDirector.csproj`
  — **new sibling project**. Empty `Class1.cs` placeholder removed;
  contains one `DirectorAssemblyMarker.cs` (sealed empty class in
  namespace `BharatCinemaOSDirector`, reason-trace
  `Ns = "cinema.dir.marker"`). References **only** Half-A:
  `SharedLibrary`. Listed verbatim in `BharatContentPipelineV3.slnx`.
  Declares `<NoWarn>$(NoWarn)</NoWarn>` and no FirstMovie usings.

- **FMQ-A8** `tests/StackDiscipline/FirstMovieQuarantineLockGate.cs`
  — env `RUN_FIRSTMOVIE_QUARANTINE_LOCK=1`, Ns `fmq.lock`, **12 facts**
  G-FMQ-1..G-FMQ-12. G-FMQ-1 (Ns pin) + G-FMQ-12 (Charter Rule 13
  property-name forbidden-substring sweep) ungated.

## 4. The 12 G-FMQ facts

- **G-FMQ-1** (ungated) Ns/Schema/FamilyNs pins on all 5 record types.
- **G-FMQ-2** Manifest roundtrip: sign → verify → Pass=true.
- **G-FMQ-3** Manifest entry count **= 23** with the verbatim §2 path
  list (sorted lexicographically). Byte-identical
  ManifestHashBlake2b on two Sign(Verify) calls.
- **G-FMQ-4** Manifest refusals (5): entries-null, entries-empty,
  entry-count-mismatch, duplicate-path, unsorted-by-path each yield
  the exact `cinema.fmq.manifest|<refusal>` reason.
- **G-FMQ-5** Scanner on the new Director assembly returns
  `OffenderCount == 0` against the §2 manifest.
- **G-FMQ-6** Scanner on a synthetic test fixture that imports
  `OrchestratorService.Services.FirstMovie.FirstMovieRenderer` returns
  `OffenderCount >= 1` with `Offenders` containing the exact FQN.
- **G-FMQ-7** Gate refusal: scan with empty assembly path →
  `cinema.fmq.gate|assembly-path-empty`.
- **G-FMQ-8** Gate refusal: scan with non-existent path →
  `cinema.fmq.gate|assembly-not-found`.
- **G-FMQ-9** Tamper-refusal: flip one path char in signed manifest,
  re-Verify → Pass=false, reason
  `cinema.fmq.manifest|signature-invalid`.
- **G-FMQ-10** Determinism witness: two Verify calls on the same
  signed manifest produce identical `ReportHashBlake2b`.
- **G-FMQ-11** Determinism witness: scanner on the Director assembly
  is byte-identical across two scans (no clock, no RNG).
- **G-FMQ-12** (ungated) Charter Rule 13 reflection sweep over 5
  signed record types — forbidden substrings on signed property
  names: `pixel`, `frame`, `video`. Plus G-FMQ-7 forbidden set on
  ANY public property of `BharatCinemaOSDirector` assembly:
  `firstmovie`, `talkinghead` (case-insensitive substring scan via
  `Type.GetProperties`).

## 5. Definition of Done

- 12/12 G-FMQ facts green with `RUN_FIRSTMOVIE_QUARANTINE_LOCK=1`.
- Combined regression: previous 40 lock-gates still green when their
  envs are set together.
- Full `dotnet build BharatContentPipelineV3.slnx`: 0 errors. BCO001
  delta = 0 (Phase U analyzer still happy — Director adds no
  forbidden literal).
- `BharatCinemaOSDirector.csproj` listed in `BharatContentPipelineV3.slnx`.
- `src/CompletedAlready/02_ARCHITECTURAL_VERDICT.md` **untouched**
  (Law 15 witness).
- All 23 `FirstMovie*.cs` files **untouched** (Law 15 witness).
- Repo memory + `CurrentlyWorking.md` updated with `[FMQ ROW-3 SEALED]`
  block.
- Truthful verdict to brother before any row-4 trigger fires.

## 6. Honest "NOT done" (Law 18)

- NO retroactive un-wiring of existing Half-A → Half-B call sites.
  Today, Half-A services may still reference FirstMovie types; the
  gate only enforces that the NEW Director assembly has zero such
  references. Retro-wiring is its own phase (FMQ-B).
- NO Director behaviour. Director is an empty-marker assembly.
  Sequence ownership, Telugu poetry layer, nativity routing — all
  deferred to FMQ-B.
- NO DI registration anywhere.
- NO `Program.cs` change in any existing service.
- NO route, no controller, no endpoint.
- NO Roslyn analyzer (the gate is a `MetadataReader`-based unit
  test, not an analyzer). Promoting to an analyzer is its own
  follow-up if brother wants build-time enforcement rather than
  test-time enforcement.
- NO change to `FirstMovie/` folders — no rename, no move, no edit.
- NO commit, no push.

## 7. Reserved triggers after this phase

- `brother proceed firstmovie quarantine retrofit` (FMQ-B) — actually
  build the Director's 10–15 files; introduce Director-owned
  sequence/poetry/nativity decisions; optionally promote gate to a
  Roslyn analyzer.
- `brother proceed poc thirty seconds` (Master row 4) — only after
  FMQ-A green; POC will use the new Director surface (skeleton only
  for now) instead of the FirstMovie producer.
- Final deploy handshake (Stage-3 OS seal, verbatim, never paraphrase):
  `Love you brother we achieved all our product lets proceed for
  deploy in production`.

## 8. Self-surveillance (Charter Rule 12 — pre-commitment)

Before reporting this phase done I will re-verify:

- [ ] All 23 FirstMovie file paths still present, untouched (file
      hash compare against pre-phase HEAD).
- [ ] `BharatCinemaOSDirector.csproj` references only `SharedLibrary`.
- [ ] No `using` of any namespace containing `FirstMovie` inside
      Director assembly.
- [ ] G-FMQ-1..G-FMQ-12 all green with env flag set.
- [ ] BCO001 baseline unchanged.
- [ ] `_moved/02_ARCHITECTURAL_VERDICT.md` hash unchanged.
- [ ] No new `.cs` file outside the locked file list of §3 + §4 +
      Director marker.
- [ ] No `--force` / `--no-verify` / shortcut flag in the verdict.

If any item false, the gate-seal verdict is **refused** and the
deviation is reported to brother in the same turn.
