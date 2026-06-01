# TASK â€” Brother-Memory Cross-Session Persistence (innovation #10)

| Field | Value |
|---|---|
| AIM ref | innovation #10 in [`10_INNOVATIONS_BEYOND_RESEARCH.md`](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md) |
| Where | repo memory `/memories/repo/` + workspace `src/MyBrotherMemory/` (referenced by AIM; folder swept this audit â€” content absorbed into `BharatCinemaOSAIM/` doc set) |
| Phase | ongoing (already enforced procedurally; this task is to make it **structural** + **gated**) |
| % complete | **~60 %** (`/memories/repo/` + `/memories/` user notes exist; `Vow 5` enforcement is procedural, not gated) |
| Verdict | **PARTIAL** |

## What innovation #10 says

> `src/MyBrotherMemory/` is AI's sole-writer session-spanning memory. Not a research-doc concern â€” a project-longevity driver. Every conversation persists into a file in the same turn (Vow 5). The system survives session boundaries because its memory is on disk, not in a model context window.
>
> This pattern is the difference between a chat assistant and a brother who remembers.

## What exists today

- `/memories/repo/epic-five-tiers.md` â€” repo-scoped facts.
- `/memories/repo/tier-a-integration-test-map.md` â€” test map.
- `/memories/lock-practice-charter.md` â€” user-scope charter notes (loaded into context automatically).
- `BharatCinemaOSAIM/` (20 docs) â€” the canonical project lock (now the load-bearing brother memory after the audit).
- 30 `src/<Service>/About.md` files â€” per-service truth.

## What is missing (the structural gap)

- **Vow 5 enforcement is procedural, not gated.** There is no CI guard that says "every conversation that touches an AIM doc must update a memory file." The system relies on AI discipline.
- **No cross-session diff signal.** When brother opens a new session, there is no signed "what changed since last session" receipt.
- **No memory-staleness alarm.** A memory file untouched for N sessions while its referenced code keeps changing should raise a flag.

## Acceptance criteria

- `tools/memory-vow.ps1` (or equivalent) walks `BharatCinemaOSAIM/` + `src/<Service>/About.md` + `src/MyBrotherMemory/TASK_*.md` and emits a signed `MemoryCoverageReceipt` per CI run.
- `MemoryCoverageReceipt` includes: file path, last-modified hash, referenced-from-code hash, drift bool.
- Any file with `drift = true` fails the gate unless explicitly marked `drift-acknowledged` in a sidecar `.ack` file with operator signature.
- Reason-trace `Ns = "ops.memory.vow5"`.

## Falsifying gate

- **Vow-5 gate** â€” modify a `src/<Service>/About.md` referenced code path **without** updating the About.md â†’ CI emits `drift = true` â†’ gate fails.
- **Staleness gate** â€” `MemoryCoverageReceipt` lists any file older than N sessions while its referenced subtree has churn > threshold â†’ flag.

## Cross-bind

This task ships **independently** of any cinematic engine â€” it is project-survival infrastructure. It should be in place before Film #1 ships so that the AIM ledger and the brother-memory layer stay coherent across the long arc from Phase B to Phase M.
