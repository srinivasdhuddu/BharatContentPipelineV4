# N15 LOCKED PLAN — DW Determinism Watchdog (v0)

> Charter Rule 1. Written before any code. Trigger fired by Brother
> (verbatim): `brother proceed n15 dw`. Date: 2026-05-28.

## Source authority

- BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md §15 BE-9
- BharatCinemaOSAIM/06_TECH_STACK.md §9 + §07_DISCIPLINE.md
- src/MyBrotherMemory/TASK_DETERMINISM_WATCHDOG.md

## Five hard alignments (Charter)

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 4.** Deterministic FP. EntryHash is Blake2b over
   canonical ASCII + BE-encoded longs. LogicalTimestamp is a
   monotonic int64 counter (Charter Rule 4: NOT a clock read).
3. **Rule 12.** Truthful verdict. v0 is the SIGNED Merkle-entry
   record + IN-MEMORY APPEND-ONLY CHAIN + SIGNED DRIFT REFUSAL +
   PURE-STATIC REPLAY DETECTOR. NO disk persistence, NO real
   kernel interception (Interceptor is a constructor helper),
   NO CI auto-replay, NO performance budget probe — those are
   honest "not done".
4. **Rule 13.** Forbidden substrings `pixel`/`frame`/`video` on
   signed surfaces. Use `KernelName`/`KernelVersion`/
   `InputCanonicalHashBlake2b`/`OutputCanonicalHashBlake2b`/
   `LogicalTimestamp`.
5. **Law 15.** Additive only. New namespace
   `SharedLibrary.Intelligence.Dw.V1.Log`. Nothing existing
   modified.

## Sub-steps

- **N15.1** `DwMerkleEntry.cs` — sealed record `(Schema,
  KernelName, KernelVersion, InputCanonicalHashBlake2b,
  OutputCanonicalHashBlake2b, long Seed, long LogicalTimestamp,
  PrevEntryHashBlake2b, EntryHashBlake2b, SignatureHex)`.
  SchemaTag `cinema.dw.entry.v1`. Signer Ns `cinema.dw.entry`.
  EntryHash recomputed from canonical concat `KernelNameAscii ||
  0x00 || KernelVersionAscii || 0x00 ||
  InputCanonicalHashAscii || 0x00 || OutputCanonicalHashAscii ||
  0x00 || seedBE8 || logicalTimestampBE8 || PrevEntryHashAscii`.
  Sign() recomputes EntryHash. Refusals: kernel-name-empty,
  kernel-version-empty, input-canonical-hash-empty,
  output-canonical-hash-empty, prev-entry-hash-empty,
  logical-timestamp-negative.

- **N15.2** `DwDriftRefusal.cs` — sealed record `(Schema,
  KernelName, ExpectedOutputCanonicalHashBlake2b,
  ObservedOutputCanonicalHashBlake2b, long LogicalTimestamp,
  RecordHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.dw.drift.v1`. Signer Ns `cinema.dw.drift`. Refusals:
  kernel-name-empty, expected-output-hash-empty,
  observed-output-hash-empty, logical-timestamp-negative.

- **N15.3** `DwAppendOnlyLog.cs` — sealed CLASS (instance).
  Ns `cinema.dw.log`. `public const string GenesisPrevHash =
  new('0', 64)`. In-memory `List<DwMerkleEntry>`. `Append(signed
  entry)` enforces: entry.EntryHashBlake2b non-empty,
  entry.SignatureHex non-empty, if Count==0 then
  entry.PrevEntryHashBlake2b == GenesisPrevHash else
  entry.PrevEntryHashBlake2b ordinal-equals last.EntryHash,
  entry.LogicalTimestamp > last.LogicalTimestamp (or
  ≥ 0 for first). `IReadOnlyList<DwMerkleEntry> Entries`,
  `int Count`. Static helper
  `VerifyEntriesChain(IReadOnlyList<DwMerkleEntry>, eExp, n) →
  bool` — each entry sig verifies + chain link + monotonic
  timestamp + (first.PrevEntryHash == GenesisPrevHash).
  `bool VerifyChain(eExp, n)` instance wraps static.

- **N15.4** `DwKernelInterceptor.cs` — pure-static helper. Ns
  `cinema.dw.interceptor`. `CanonicalHashHex(string canonical)`
  → Blake2b hex of ASCII bytes. `BuildEntry(kernelName,
  kernelVersion, inputCanonical, outputCanonical, seed,
  logicalTimestamp, prevEntryHash)` → UNSIGNED DwMerkleEntry
  via Assemble using hashed canonical strings. Refusals
  bubbled from Assemble.

- **N15.5** `DwDriftDetector.cs` — pure-static. Ns
  `cinema.dw.detector`. `Replay(IReadOnlyList<DwMerkleEntry>
  entries, Func<string, string, string, string> kernelOf) →
  (bool IsDrift, DwDriftRefusal? UnsignedRefusal)`. For each
  entry: observedCanonical = kernelOf(KernelName, KernelVersion,
  InputCanonicalHashBlake2b); observedHash =
  DwKernelInterceptor.CanonicalHashHex(observedCanonical); if
  observedHash != entry.OutputCanonicalHashBlake2b
  (OrdinalIgnoreCase) → return (true, unsigned refusal at this
  entry's timestamp). Else continue. Returns (false, null) if
  all match. Refuses: entries-null, kernel-of-null.

- **N15.6** `DwGate.cs` — Ns `cinema.dw.gate`, FamilyNs
  `cinema.dw`, AuditDetail `determinism-drift`. Three methods:
  - `Validate(log, eExp, n)`: log non-null,
    log.VerifyChain(eExp, n) returns true; else throws
    `cinema.dw|determinism-drift`.
  - `ValidateEntries(entries, eExp, n)`: static helper —
    DwAppendOnlyLog.VerifyEntriesChain.
  - `ValidateRefusal(refusal, eExp, n)`: refusal.Verify.

- **N15.7** `tests/StackDiscipline/DwLockGate.cs` — env
  `RUN_N15_LOCK=1`, Ns `n15.dw.log.lock`. 12 facts
  G-N15-1..G-N15-12. G-N15-1 + G-N15-12 ungated.

## 12 G-N15 facts

- **G-N15-1** (ungated) pins.
- **G-N15-2** DwMerkleEntry roundtrip + EntryHash recompute
  binding.
- **G-N15-3** DwDriftRefusal roundtrip.
- **G-N15-4** Append-only log: 3 chained entries; VerifyChain
  true; Count==3.
- **G-N15-5** = **G-DW1** append-only invariant — mutate one
  historical entry's `KernelName` via `record with` without
  re-signing; VerifyEntriesChain returns false (sig fails AND
  chain link breaks).
- **G-N15-6** Append refuses non-monotonic timestamp.
- **G-N15-7** Append refuses prev-hash mismatch.
- **G-N15-8** = **G-DW2** drift detector — 3 entries built
  from kernelOfDeterministic (echoes input as output); replay
  with kernelOfDeterministic → IsDrift=false; replay with
  kernelOfDriftAt2 (returns "drift" for 3rd entry) →
  IsDrift=true; UnsignedRefusal non-null;
  ExpectedOutputCanonicalHashBlake2b matches entry[2];
  Observed != Expected; Sign refusal + Verify roundtrip.
- **G-N15-9** = **G-DW3** coverage witness — 4 entries with 4
  distinct KernelNames ("bpf","ras","cas","trg"); chain
  verifies; distinct-kernel count==4.
- **G-N15-10** entry refusals (5): kernel-name-empty,
  kernel-version-empty, input-canonical-hash-empty,
  output-canonical-hash-empty, logical-timestamp-negative
  (=-1L).
- **G-N15-11** gate refuses tampered log — build 3-entry log
  signed; mutate entry[1].KernelName via `with`; expose entries
  list; Gate.ValidateEntries throws
  `cinema.dw|determinism-drift`.
- **G-N15-12** (ungated) Charter Rule 13 reflection over 2
  signed record types (DwMerkleEntry, DwDriftRefusal).

## Definition of Done

- 12/12 G-N15 facts green with `RUN_N15_LOCK=1`.
- 21-env-flag combined regression: 437 passed / 0 failed
  (425 + 12).
- Full `dotnet build BharatContentPipelineV3.slnx`: 0 errors,
  220 warnings, 0 BCO001 delta.
- Repo memory `/memories/repo/pre-filmone-ladder.md` updated
  with N15 SHIPPED block.

## Honest "NOT done"

- NO disk-backed Merkle log — DwAppendOnlyLog is in-memory
  `List<DwMerkleEntry>` only; no filesystem persistence; no
  `dw-log/` directory.
- NO real kernel interception — `DwKernelInterceptor` is a
  constructor helper that takes canonical strings supplied by
  the caller; it does NOT wrap any actual kernel call site
  (SilKernel, RasSamplePlanner, BalSolver, etc.); zero call
  sites are wired.
- NO CI auto-replay — `DwDriftDetector.Replay` is a pure
  function; no orchestrator / scheduler / cron / pipeline step
  invokes it on the last N entries.
- NO E35–E51 epic coverage — the spec's "every Bharat Engine
  kernel + every E35-E51 derivation logs at least one entry"
  is NOT enforced; G-DW3 ships as a 4-kernel-name witness only.
- NO performance budget probe — the spec's "≤ 5% overhead on a
  Film#1 fixture" claim is NOT measured; there is no benchmark.
- NO clock-source enforcement — `LogicalTimestamp` is an int64
  passed by the caller; nothing prevents a caller from feeding
  `DateTime.UtcNow.Ticks`. v0 is a contract, not a runtime
  guard. (`Timestamp_LogicalNotWall` is honoured by NAMING
  intent only.)
- NO PCDU/BPF/CAS/RAS/TRG binding — DW entries do not yet
  reference upstream signed bundle hashes.

## Next reserved trigger (Brother only, verbatim)

`brother proceed n16 ccl`.

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N15 — DW Determinism Watchdog
- Substrate folder: `src/SharedLibrary/Intelligence/Dw/V1/Log/`
- Lock-gate file: `tests/StackDiscipline/DwLockGate.cs`
- Env flag: `RUN_N15_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
