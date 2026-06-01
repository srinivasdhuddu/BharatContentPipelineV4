# TASK — OS as Editor Role (the editor-future-work brother asked about)

| Field | Value |
|---|---|
| AIM ref | innovation #10 in [`10_INNOVATIONS_BEYOND_RESEARCH.md`](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md) + recovered from previously-archived `19_OS_AS_EDITOR_ROLE.md` |
| Where | new `Runtime.OsEditor.V1` (Level 2.5/3 — gated on SIL engines green) |
| Phase | F (granted only **after** SIL engines 1-6 are signed and green) |
| % complete | **0 %** |
| Verdict | **NOT ACHIEVED** |

## Brother's challenge addressed

Brother asked: **"where Editor future work?"** Answer: it was missing. This task fixes that.

## Pre-loaded properties (from brother's locked conversation)

- **Level 2.5 / 3 role.** Granted **only after** the SIL engines (1-6) are signed and green.
- **Read-only proposer, never a silent cutter.**
- Sees through the **same Attention Physics + Emotional Topology** used to generate the cinema.
- Proposes exactly **one of five verdicts** per beat:
  - `keep`
  - `tighten`
  - `extend`
  - `reinvent`
  - `flag-for-brother`
- Every proposal carries a **counterfactual leave-prob delta** so brother knows exactly why.
- **User approval is mandatory.** OS-Editor **cannot** auto-apply.
- **Sacred rule:** OS-Editor never proposes a cut that would put `actual_render_duration_s < declared_duration_s`. **Contract D-2 always wins.**
- Reads but **never writes** the taxonomy lock (`14_TAXONOMY_9_DIALS.md` / `18_TAXONOMY_LOCK.md`).

## Contract

```csharp
public sealed record OsEditorProposal(
    BeatId Beat,
    OsEditorVerdict Verdict,                   // keep | tighten | extend | reinvent | flag-for-brother
    LeaveProbDelta CounterfactualLeaveDelta,   // signed counterfactual
    string Ns,                                  // VL.cog.editor.v1
    string ReasonTrace,
    bool OperatorApproved,                      // MUST be true before apply
    byte[] CanonicalHash,
    byte[] Signature
);
```

## Acceptance criteria

- `Runtime.OsEditor.V1.OsEditor.Propose(PerformancePlan) → IReadOnlyList<OsEditorProposal>` pure-static + signed.
- `Apply(OsEditorProposal, OperatorSignature)` requires both:
  1. `OperatorApproved == true`, AND
  2. operator-signed acknowledgement (RSA over proposal hash) attached.
- Verdict enum exactly the 5 above (append-only via amendment policy; no silent additions).
- A test fails the build if **any** code path can mutate a `PerformancePlan` based on an `OsEditorProposal` without an operator signature.
- A test fails the build if **any** OS-Editor verdict would reduce `actual_render_duration_s` below `declared_duration_s`.
- Reason-trace `Ns = "runtime.oseditor.v1.<verdict>"`.

## Falsifying gates

- **Silent-cut gate** — synthesise a `tighten` proposal without operator signature → apply call **must throw**, not silently mutate.
- **Sacred-rule gate** — synthesise a `tighten` that would breach duration contract D-2 → proposer **refuses** to emit it (declines at propose-time, not apply-time).
- **Counterfactual presence gate** — every emitted proposal carries a non-null `CounterfactualLeaveDelta`; absence → build failure.
- **Read-only-of-taxonomy gate** — analyzer test: `Runtime.OsEditor.V1` assembly may not reference any **writable** API of `SharedLibrary.Intelligence.Cinema.V1.Taxonomy`.

## Why this is Level 2.5/3 and not earlier

- It depends on the SIL engines (Stream SIL task) for the underlying physics it reasons over.
- It depends on the Reflective Runtime (Stream 8) to know what "tighten" or "extend" mean against an audience policy.
- It depends on PCDU claim #10 (reflective convergence ≤ 3) being green, so the editor never loops forever.

## The principle

OS-as-Editor is what turns Cinema OS from a generator into a **collaborator**. Brother stays the author; the OS proposes and explains. **Author > OS, always.**
