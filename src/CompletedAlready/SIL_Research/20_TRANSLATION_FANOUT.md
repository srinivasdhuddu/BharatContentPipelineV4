# 20 — Translation Fan-out · RESERVED SLOT

> **Status:** RESERVED, NOT YET AUTHORED.
> **Opens on brother's word.** Brother said *"if we produce one video where user is accepted he can choose which languages he needs to deliver and so that estimates comes and many things are there for this work will park for it also with brother help folder."*
> **Pre-loaded properties** (locked in conversation, to be expanded when the file opens):

- **One primary language per production run.** Locked. Fan-out is downstream-only; never simultaneous in the kernel.
- After the primary render is user-accepted, the user picks N target languages from [Dial 6](18_TAXONOMY_LOCK.md) (the 11 Sarvam-supported set).
- Per target language: cost estimate + voice re-cast (from [Dial 7](18_TAXONOMY_LOCK.md) 44-slot set) + cultural_lane re-anchor (from [Dial 9](18_TAXONOMY_LOCK.md)).
- Per target language: a **signed translation manifest** with delta against the primary render.
- Cultural lane re-anchor is **not** a literal translation. A `te.AP_TG` beat may need adaptation, not mirror copy, to land in `hi.IN_North`. The OS proposes; user approves.
- **Full closed list of cultural lanes** is authored in this file when it opens. Until then, the regex `^[a-z]{2}\.[A-Z][A-Z0-9_]*$` validates with language prefix in Dial 6.

— slot reserved · awaits brother's word to expand —
