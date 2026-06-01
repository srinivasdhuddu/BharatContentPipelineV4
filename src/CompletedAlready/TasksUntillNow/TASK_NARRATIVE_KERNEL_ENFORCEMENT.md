# TASK_NARRATIVE_KERNEL_ENFORCEMENT — LLMs Are Narrators, Never the Brain

> **Closes AIM gap V4-G2.** Spec source: [`BharatCinemaOSAIM/05_RUNTIMES.md`](../../BharatCinemaOSAIM/05_RUNTIMES.md) §Narrative — *"**Hard rule:** **LLMs are narrators, never the brain.** The narrative emerges from pressure-field evolution; an LLM may render a beat into dialogue but never decides what the beat is."*

## Why this exists

The AIM law is stated. The architecture to **enforce** the law is missing. Today the LangGraph orchestrator could call an LLM with a free-form prompt and the result would be a beat. Tomorrow's audit would fail. This task adds the `NarrativeKernel` that sits **above** every LLM call and issues structured `RenderBeatDirective` records the LLM must obey.

## Scope

1. `NarrativeKernel` — pure-static. Consumes pressure-field state (E43 NES output) → emits `RenderBeatDirective` records. NO LLM call.
2. `RenderBeatDirective` — sealed record. Fields: `SceneId`, `BeatId`, `ApprovedBeatShape` (enum from kernel), `EmotionalAxes`, `CharacterPressures`, `LineConstraintToken[]`, `Seed`, `KernelTraceId`, `SigBlake2B256`.
3. `LLMNarrationAdapter` — only entry-point for any LLM call inside the system. Refuses any prompt whose payload is not a verified `RenderBeatDirective`. Wraps the LLM call, validates output against the directive's `LineConstraintToken[]`, signs the result, returns.
4. `NarrativeAuditor` — runs across every emitted dialogue line in `PerformancePlan`. Verifies provenance chain: `dialogue_line → llm_call → RenderBeatDirective → NarrativeKernel → E43 NES → ENS pressure-field`. Any break = signed refusal record.

## Definition of Done

- All four types ship as sealed primary-constructor records / pure-static classes.
- Every `RenderBeatDirective` carries `private const string Ns = "VL.narrative.kernel";` echoed in `Reason`.
- Every `LLMNarrationAdapter.Narrate(...)` call writes a row to `LLMCallReceipt` ledger (signed).
- No code path in the repo can call an LLM client without passing through `LLMNarrationAdapter`. Enforced by an architectural test (Roslyn or reflection-based) that fails the build if any project references LLM client packages directly outside `LLMNarrationAdapter`.

## Falsifying gates

- **G-N1:** Architectural test — grep for forbidden LLM-client `using` statements outside the adapter → must return zero hits in production code.
- **G-N2:** Replay: feed the same pressure-field + seed twice → directive is byte-identical.
- **G-N3:** Tamper a `RenderBeatDirective.SigBlake2B256` → `LLMNarrationAdapter` refuses with signed audit entry.
- **G-N4:** End-to-end test on Film#1 — every dialogue line in `PerformancePlan` traces to ENS via the chain above.

## Dependencies

- [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md) (E43 NES)
- [TASK_STREAM_07_WORLD_NARRATIVE.md](./TASK_STREAM_07_WORLD_NARRATIVE.md) (orchestration surface)
- [TASK_FALSIFIABLE_GATES_SPINE.md](./TASK_FALSIFIABLE_GATES_SPINE.md) (G-N* roll into G-spine)

## Phase

D (parallel with SIL). Trigger phrase: `brother proceed narrative kernel`.

## Honesty marker

Today the law is documented and not enforced. Status: **not started**. This task makes the law structural, not procedural.
