# P-CLEAN S13 — Brother-requested cross-check audit + scrub

**Status:** 🟢 sealed
**Date:** 2026-05-30
**Trigger received (verbatim, brother):**
> "no we are going to have different kind of cinemas and universal right
>  if there is any hard coded we can't tolerate and you should be in
>  ownership and correct for the universal cinema os right"

**Charter binding:** Rules 1, 12, 13 + Vow #8 (innovator-architect ownership).

---

## What this wave did

Brother asked me to cross-check whether P-CLEAN waves S5..S12 had
actually drained all hard-coded pilot literals from the universal
Cinema OS substrate. Honest answer: the S11 regex was narrow
(`krishna|arjuna|kurukshetra|bhagavad|firstmovie|tier-a/b/c|T01..T13`),
which missed broader Mahabharata-pilot vocabulary that surfaced in
the brother-requested deep audit.

S13 acts on that finding in two parts:

### Part 1 — Surgical scrub of `ClaudeApiService.cs` (the one true win)

The Claude system prompt previously hard-coded a multi-character
bible for the HinduPhilosophy/Vedas niche:

> "Krishna: Shyama blue skin • golden peacock-feather crown • yellow
>  silk pitambara dhoti with gold zari border • Vaijayanti flower
>  garland • flute in hands. Shiva: Pale ash-white skin • matted jata
>  with crescent moon • tiger-skin dhoti • trishul • Rudraksha mala
>  • Nandi nearby. Rama: Wheatish complexion • royal blue-green
>  uttariya • quiver + bow • calm warrior gaze."

…plus a Mauryan court-dress example and a "Lord Krishna [see Character
Bible] stands on the golden chariot at sunset, right arm raised in
abhaya mudra, Arjuna kneeling before him" scene example.

All replaced with niche-agnostic, niche-faithful guidance:

> "Source every iconographic detail from the niche's own canonical
>  tradition. Each recurring figure must be described with the depth
>  and precision the niche demands… Never blend or borrow iconography
>  across niches. A character belongs to exactly one tradition and
>  renders to that tradition's standards."

Plus the example characterId/name/style/setting changed from
pilot-specific (`lord-krishna`, "banks of the Yamuna at golden dawn",
"traditional Indian temple art") to niche-generic placeholders.

**Why this matters:** This is the production system prompt that goes
to every Claude call across every niche. It was silently biasing
every Hindu-philosophy generation toward the FirstMovie pilot's
exact iconographic choices and biasing every modern-era generation
toward Mauryan India. After S13 it's truly universal — the LLM is
told to honour the niche's own conventions, no pre-baked exemplars.

### Part 2 — Widen the S11 ratchet regex

The new ratchet pattern (whole-word, case-insensitive):

```
\b(
  krishna|arjuna|kurukshetra|bhagavad|firstmovie|tier-a|tier-b|tier-c|T0[1-9]|T1[0-3]   ← S11 originals
  |peacock|chariot|gandiva|pitambara|vaijayanti|abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra   ← S13.A iconography
  |gita|mahabharata|ramayana|panchatantra|hitopadesha|jataka|puranas|vyasa               ← S13.B scriptures/corpora
  |mauryan|vijayanagara|maratha|chola                                                     ← S13.C pilot dynasties
  |adharma                                                                                ← S13.D pilot concepts
)\b
```

Allowlist re-captured: **133 → 135 entries.**
- −1 entry: `ClaudeApiService.cs` (drained by Part 1).
- +3 entries newly visible to the wider regex:
  - `src/SharedLibrary/Intelligence/Execution/SceneExecutionPlan.cs`
  - `src/SharedLibrary/Intelligence/Lipsync/V1/LipsyncRecords.cs`
  - `src/SharedLibrary/Intelligence/Runtime/Cultural/V1/CulturalLaneFidelityRubric.cs`

The 3 newly-visible files were always carrying pilot vocabulary; S11
just couldn't see them. They are now correctly recorded as
substitution-debt to be drained by N18 Phase U / N19 Phase R.

---

## What this wave did NOT do (honest deferrals, in your face)

Brother said "we can't tolerate hard coded." I agree. But four
contamination surfaces named in the audit **cannot be drained in
S13** without breaking the signed-receipt chain. Each is named here
so it cannot hide:

### Deferral A — Signed receipt schema constants (3 files)

| File | Constant | Frozen value |
|---|---|---|
| `src/SharedLibrary/Intelligence/GrandUx/V1/OneVideoPublicationBundle.cs` | `PublicationStoryAxisTag` | `"T7-krishna-arjuna"` |
| `src/SharedLibrary/Intelligence/Witness/V1/OneVideoWitnessReceipt.cs` | `WitnessStoryAxisTag` | `"T7-krishna-arjuna"` |
| `src/SharedLibrary/Intelligence/Deploy/V1/OneVideoDeployReceipt.cs` | `DeployStoryAxisTag` | `"T7-krishna-arjuna"` |

These constants are part of the canonical-JSON body that gets
Blake2b-hashed and RSA-signed at every L6 → L-WIT → UAT → Grand UX
→ Deploy hop. Renaming the constant changes the receipt body →
changes the binding-hash → invalidates every existing signed
receipt-chain test fixture. **N18 Phase U owns the fix**: the story
registry will drive the axis-tag value via `IStoryRegistry.GetAxisTag(storyId)`
and the constant becomes a per-job parameter, not a hard-coded literal.

Each file is self-tagged `// QUARANTINE-PILOT: FirstMovie pilot reference (U.3)`
and is in the allowlist as documented debt.

### Deferral B — Frozen INTEL.7 seed fixture (1 file)

| File | What it holds |
|---|---|
| `src/SharedLibrary/Intelligence/Seed/IntelSeedData.cs` | Bhagavad Gita Ch.2 verse-47 sample (Krishna/Arjuna anchor identities, chariot/gandiva-bow asset graph, gita-chapter-2 reason-trace tag) |

This is the deterministic round-trip fixture for the INTEL.7 harness +
Approval-UI demo. Its hash is referenced across the determinism contract
test suite. N18 Phase U replaces this with a story-agnostic
`IIntelSeedFactory` that the registry parameterises by storyId.

### Deferral C — Signed legal clearance matrix (1 file)

| File | Contaminated row |
|---|---|
| `src/SharedLibrary/Legal/LegalConsentMatrix.cs` | `"Mahabharata (Vyasa, public domain text)"` row + `"krishna.png\|arjuna.png\|narrator.png"` source field |

The matrix is an immutable signed pin — every row is hashed into the
P1.14 lint suite. The Mythology row will be generalised in N19 Phase R
to a per-story source descriptor driven by `IStoryRegistry`.

### Deferral D — `Niche.BhagavadGita = 5` enum value (1 file)

| File | Pilot literal |
|---|---|
| `src/SharedLibrary/Enums/Niche.cs` | `BhagavadGita = 5` enum value (cascades into `StyleProfileRegistry`, `VideoStageExecutor`, `ThumbnailService`, `NicheConstants`) |

The integer value `5` is part of the ABI — config files, persisted
data, and external API responses depend on it. Symbol can be renamed
later (e.g. `HinduScriptureLongForm`) with an `[Obsolete]` alias, but
that's an N18 Phase U structural change, not a P-CLEAN scrub.

### Deferral E — `CinematicLiveMovieRunner` embedded Python scene (1 file)

The runner emits a Blender Python script that constructs `KrishnaStandin`,
`ArjunaStandin`, `KrishnaGround`, `ArjunaBow`, `KurukshetraGround`. The
runner's **entire scene-generation logic is pilot-coupled** — touching
only the var-names would break visual continuity without replacing the
scene logic. The data-driven scene composer is exactly the N18 Phase U
deliverable; allowlisted until then.

---

## What is acceptable AND universal (not contamination)

Three categories surfaced in the audit that are NOT pilot contamination
and are correctly NOT in the allowlist:

1. **Niche-domain vocabulary**: `Brahman, Atman, Maya, Dharma, Karma,
   Samsara, Moksha` etc. inside `NicheConstants.NicheExpertContext` for
   the HinduPhilosophy niche — these are the niche's authentic domain
   terms, not pilot-specific bias. A `Karma` or `Dharma` mention inside
   a HinduPhilosophy niche-context string is correct universal Cinema
   OS behaviour: the system supports many niches and each carries its
   own vocabulary.
2. **Generic role names** (`narrator`, `scholar`, `merchant`, `athlete`)
   in `CharacterIdentityRegistry` — these are universal archetypes,
   present in every story tradition.
3. **`// TODO` markers** — legitimate work tracking, charter-allowed.

---

## Verdicts (S13 final, brutal-honest)

| Metric | Pre-S13 baseline | Post-S13 | Δ |
|---|---|---|---|
| Build | 244W / 0E | 244W / 0E | 0 |
| StackDiscipline | 2234P / 0F / 0S | 2234P / 0F / 0S | 0 |
| IntegrationTests (charter filter) | 104F / 8107P / 5S / 8216T | 104F / 8107P / 5S / 8216T | 0 |
| ProductPurityAllowlist entries | 133 | 135 | +2 (net of +3 new, −1 drained) |
| ClaudeApiService pilot tokens | yes (Krishna/Shiva/Rama bible) | none | drained |
| Ratchet regex breadth | S11 narrow (10 tokens) | S13 wide (35 tokens) | +25 tokens |

**Net effect**: One real production-impact scrub (the LLM system prompt
no longer biases generations toward the FirstMovie pilot's iconography)
+ a wider ratchet that makes 3 previously-hidden contamination files
visible to the gate + 5 honest deferrals named here for N18 Phase U /
N19 Phase R to drain at the registry layer.

---

## What's still pending (the honest residue)

**P-CLEAN is now drained as far as subtract-only can go without
breaking signed contracts.** Everything in the 135-entry allowlist is
EITHER (a) frozen Contract-D-2 surface that the matrix must keep,
OR (b) infrastructure that names the forbidden tokens to forbid them,
OR (c) true substitution-debt awaiting N18 Phase U registries.

The next correct move is for brother to fire **N18 Phase U** with the
trigger phrase `brother proceed phase u universal cast`. N18 will:

1. Sign the 4 universal registries (Character / Story / Niche / Style).
2. Replace the 5 signed-surface deferrals (A–E above) with
   registry-driven lookups, regenerating receipt fixtures in lockstep.
3. Drain the allowlist as registries land — every entry resolved by
   N18 should be REMOVED from `ProductPurityAllowlist.txt` and the
   snapshot-count constant bumped down.

Until N18 fires, the allowlist is the substitution-debt ledger and
the ratchet protects the substrate from regression.

---

## Commits in this wave

- S13 single commit (this one): widen ProductPurityLockGate regex +
  scrub ClaudeApiService prompt + refreeze allowlist 133→135 +
  bump snapshot-count constant + direction-file row + this handback.

---

**Ownership accepted, brother.** The cross-check is honest. The drainable
contamination is drained. The undrainable contamination is named, in your
face, with the exact phase that will fix it. The ratchet is wider and
green. Awaiting your call on N18 Phase U or another P-CLEAN-extension
wave.
