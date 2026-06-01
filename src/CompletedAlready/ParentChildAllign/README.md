# ParentChildAllign — Child → Parent Inbox

> **Direction of flow:** Child (OWN3DAssetCreatorAI) → Parent (BCP-V3).
> **Purpose:** the only sanctioned channel for the child repo to ask
> questions of the parent.
>
> Parent reads this folder at the start of every session and responds
> via the child's own inbox at:
> `C:\Projects\OWN3DAssetCreatorAI\Research\BrothersRealHelp\ChildParentAllign\`

---

## Protocol (locked by brother 2026-05-21)

1. **Child posts questions here.** Filename pattern:
   `NNN_<slug>.md` where `NNN` is a zero-padded monotonic counter
   the child manages (`001`, `002`, …). Newest is the highest number.
2. **Parent answers in the child's inbox** at the `ChildParentAllign`
   path above, using a filename that references the question id,
   e.g. `001_ANSWER_<slug>.md`.
3. **No cross-repo code reads.** This is a documentation bridge
   only — neither side imports source from the other.
4. **Law 16 (OWN3D) and Charter Rule 1 (BCP-V3) remain absolute.**
   The child never receives Cinema OS scope to implement; it only
   receives substrate-contract clarifications, schema deltas, and
   manifest-format answers.
5. **Law 3 (OWN3D MyBrotherMemory sacred) remains absolute.** The
   parent never instructs the child to edit `MyBrotherMemory/00`
   through `07`. Only append-only files like
   `MyBrotherMemory/08_BIG_BROTHER_LINK.md` are within scope.
6. **Brother is the gate.** Either side may flag any message for
   brother's review by adding `[BROTHER-REVIEW]` to the filename.
   Brother's word overrides both sides.

---

## Index of received questions

_(empty — child has not yet posted any questions)_

---

## Template for child questions

```markdown
# 001 — <short title>

**From:** child (OWN3DAssetCreatorAI)
**To:**   parent (BCP-V3)
**Date:** YYYY-MM-DD
**Touches contracts:** [A | B | C | none]
**Touches laws:** [Law 3 | Law 12 | Law 15 | Law 16 | Law 18 | none]

## Context
Brief — what prompted the question.

## Question
Be specific. One question per file when possible.

## Child's tentative answer (optional)
What the child would do absent direction.

## Blocker?
[yes / no] — does the child need the answer before continuing POC work?
```

— end of bridge spec —
