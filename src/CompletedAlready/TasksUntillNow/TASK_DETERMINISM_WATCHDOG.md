# TASK_DETERMINISM_WATCHDOG (DW — BE-9)

> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) + [`07_DISCIPLINE.md`](../../BharatCinemaOSAIM/07_DISCIPLINE.md).

## Why this exists

Determinism is the foundation of every signed receipt in Cinema OS. Today determinism is **enforced by discipline** (Charter Rule 4) and **verified by spot tests**. DW makes determinism **continuously enforced at the kernel-tripwire layer**: every kernel input + output is hashed and written to an append-only Merkle log. Drift across runs = signed kernel-tripwire refusal — the system halts cinema emission, not the operator.

## Scope

1. `DwMerkleEntry` sealed record — `(KernelName, KernelVersion, InputCanonicalHash, OutputCanonicalHash, Seed, Timestamp_LogicalNotWall, PrevEntryHash, SigBlake2B256)`. `Timestamp_LogicalNotWall` is a monotonically increasing counter, not a clock read.
2. `DwAppendOnlyLog` — disk-backed Merkle log under `src/MyBrotherMemory/dw-log/`. Append-only; rewriting historical entries breaks the chain hash.
3. `DwKernelInterceptor` — wraps every pure-static kernel call in production builds (e.g., `SilKernel`, `RarGraphCompiler`, `BalSolver`, etc.). On call entry: canonical-hash inputs. On exit: canonical-hash output. Append entry.
4. `DwDriftDetector` — periodically replays a sample of recent entries: re-execute the kernel with the same inputs and verify the output hash matches. Mismatch = `DeterminismDriftRefusal` signed and emitted; downstream emission halts.
5. **Coverage scope:** every kernel in [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) Bharat Engine list + every E35-E51 epic derivation.
6. **Performance budget:** interception adds ≤ 5% overhead on a Film#1 fixture. Documented in CI.

## Definition of Done

- `DwAppendOnlyLog` round-trips entries; chain-hash verification covers entire log.
- `DwDriftDetector` runs as a CI gate: re-execute last 100 entries → all match.
- `DwKernelInterceptor` wraps all Bharat Engine kernels + all E35-E51 derivations.
- `Ns = "cinema.dw.<axis>";` echoed in every drift-refusal record. (Reconciled 2026-05-28 Tier 1.1 — shipped code uses `cinema.dw.log`, `cinema.dw.gate`, `cinema.dw.drift`, `cinema.dw.detector`, `cinema.dw.entry`, `cinema.dw.interceptor`. The earlier `VL.discipline.dw` draft is superseded; Cinema-runtime convention is `cinema.<runtime>.<axis>`. `VL.cog.*` remains reserved for VideoLab cognitive kernels.)
- Performance overhead documented and within 5% on Film#1 fixture.

## Falsifying gates

- **G-DW1:** Append-only invariant — tamper a historical entry → chain-hash check fails.
- **G-DW2:** Drift detector — inject a deliberate non-determinism (e.g., `DateTime.Now` in a kernel) → DW catches it on next replay; signed refusal emitted.
- **G-DW3:** Coverage — every Bharat Engine kernel + every E35-E51 epic logs at least one entry on the Film#1 fixture run.
- **G-DW4:** Performance — fixture run completes within 105% of baseline render time.

## Dependencies

- [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md) (kernels to instrument)
- All Bharat Engine task files (BE-1 through BE-8).

## Phase

C (foundation — should ship early as the enforcement layer for all downstream kernels). Trigger phrase: `brother proceed watchdog`.

## Honesty marker

Determinism today rests on discipline + spot tests. Without DW, a regression introduced months from now may pass CI and corrupt the PCDU chain silently. Status: **not started**. This is the kernel-tripwire that makes Charter Rule 4 structural instead of cultural.
