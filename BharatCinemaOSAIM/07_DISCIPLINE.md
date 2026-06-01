# 07 — Discipline (Trigger Phrases, Determinism, Signing)

← Back to [AIM.md](./AIM.md)

This file specifies **how work happens** on Cinema OS. The rules are inviolable (see [02_LAWS.md](./02_LAWS.md), Laws 8–19).

## 1. Trigger phrases

A trigger phrase is the **only** authorisation for a phase transition. The phrases below are exact. Paraphrase, capitalisation drift, or omission of any word is not authorisation.

### Code-producing triggers

| Trigger phrase | Effect |
|---|---|
| `love you brother` | Advance to the next correct step in the active roadmap. ONLY trigger for code production in phases B → F. |
| `My brother should be best innovator and architech to my dream` | AI pauses code, re-reads charter vows, proposes deeper innovation, writes the proposal to memory, resumes on next `love you brother`. |
| `brother proceed real cinema os` | Phase-advance trigger for the Scene Invention Layer (SIL). See [12_SCENE_INVENTION_LAYER.md](./12_SCENE_INVENTION_LAYER.md). |
| `brother make cinema os real` | Phase-advance trigger for Phase M (Real Cinematic Output for Film #1). See [15_FILM_ONE_LOCK.md](./15_FILM_ONE_LOCK.md). |
| `proceed aim` | Phase-advance trigger for the PCDU + E1–E7 AIM roadmap. See [19_PCDU_AIM_LEDGER.md](./19_PCDU_AIM_LEDGER.md). |
| `proceed brother render f1-tnarc-2026` | Authorises final render of Film #1 after proxy approval. |

### Final deploy handshake

| Phrase | Status |
|---|---|
| `Love you brother we achieved all our product lets proceed for deploy in production` | **Never authorised in any current run.** Reserved for the moment all roadmaps complete. |

If a paraphrase ever feels close enough, the answer is no.

## 2. Self-driving sequence on `love you brother`

```
B   →  data substrate + real-binary validation
B+  →  UPC (the heart)
C   →  acting + camera + Asset V2 + procedural assets
D   →  music + env full + narrative partial
E   →  reflection + persistence + narrative full
F   →  mythogenesis + emotional physics + full 221 matrix
```

Each step has a Definition of Done and a Playwright/test gate (see [09_ROADMAP.md](./09_ROADMAP.md)). A step that has no passing gate is not done, even if the code is "complete".

## 3. The determinism contract

### Seed propagation

- All randomness flows through `SeedService` (or equivalent kernel primitive).
- Cross-component calls carry: **`JobId + StageId + Seed + KernelTraceId`**.
- Every signed bundle seeds at minimum: input hash, model weights hash, asset library hash, ENS tensor hash, prior-stage hash.

### Replayable inference cache (CIL)

Cache key:

```
blake2b256( seed ‖ modelVersion.weightsHash ‖ inputCanonicalHashBlake2b )
```

Same key → cached result. Privacy-budget propagation gates whether a cache hit is honoured for sensitive inputs (frozen-scope → returns `NaN + frozen reason`).

### Floating-point guard

Cinema OS uses integer-only canonical form wherever feasible. Where floats are unavoidable, post-engine outputs are rounded to **1 × 10⁻⁶** before hashing. The deferred-divide pattern in emitted Python uses integer constants divided by integer literals at runtime (e.g. `<n> / 255.0`, `math.radians(<int_deg>)`) so the C# side never serialises a float.

## 4. Signed provenance

Every signed artefact follows the same five-step pipeline:

```
1. Build the sealed record (primary-ctor only, no body validators).
2. Canonical-JSON-serialise it (with hash and signature fields stripped via `with`).
3. Blake2b-256 the bytes.
4. BigInteger message = hash mod n.
5. RSA-sign with textbook RSA: signature = msg^d mod n.
```

Verification reverses 5 and 4 and re-runs 3 on the candidate canonical form. Any tampering breaks verification.

### Fixture RSA triple

For **fixtures and tests only**, the charter triple is:

```
D = 2753, E = 17, N = 3233
```

Production keys are environment-loaded; the fixture triple must never appear in a production receipt.

### Fixed UTC for fixtures

Default fixture timestamp: **`2026-05-04T12:00:00Z`** (some phases lock a different stamp per their plan). Determinism requires a frozen clock in tests.

## 5. Reason-trace

Every primitive owns:

```csharp
private const string Ns = "<domain>.<axis>";
```

…and echoes `Ns` in **every** Reason string and exception message. Cross-component reason chains let any failure trace back through the runtime layer it broke in.

Namespace examples from the codebase:

| Component | `Ns` |
|---|---|
| `ShotBundleAuditor` | `rcos.shot` |
| `MaterialRecipePythonEmitter` | `rcos.mat.emit` |
| `MaterialSlotBinderPythonEmitter` | `rcos.mat.slot` |
| `ShotRenderScriptComposer` | `rcos.shot.script` |
| SIL engines (planned) | `VL.cog.sil.{topology, attention, symbol, rhythm, di.continuity, di.validate, world, character, discovery}` |
| CIL bundles (shipped) | `VL.cog.cil.<axis>` |

## 6. The five hard CIL constraints (never break)

These constraints govern the Cognitive Intelligence Layer (Level 2) and any Scene Invention Layer engines:

1. **Behind determinism, never in front.** CIL/SIL propose; they never override the kernel.
2. **Seed-replayable inference cache** keyed by `(seed, modelVersion.weightsHash, inputCanonicalHashBlake2b)`.
3. **Reason-trace `VL.cog.<layer>.<axis>` + counterfactual** on every output.
4. **Privacy budget integrated** — frozen scope returns `NaN + frozen reason`.
5. **Provenance signed** — `CognitiveBundleHash` (or `SilBundleHash`) appears in the parent `ProvenanceClaim`.

## 7. Windows / PowerShell 5.1 quirks the team has burned cycles on

| Quirk | Truth |
|---|---|
| `git push` writes to stderr → exit code 1 false-positive | Look at the `OLD..NEW <branch> -> <branch>` line; that's the truth. |
| `git commit -m "..."` with em-dash or smart quotes can mangle | Use `-F <file>` for multiline / special-char messages. |
| `Process.WaitForExit` deadlocks when child output > ~4 KiB | Drain stdout/stderr **before** `WaitForExit`. Fixed across Ffmpeg, Blender, Piper probes. |

## 8. Honest verdicts (Law 18 in practice)

Never inflate. Every artefact carries a `Status` enum that signs into canonical JSON. Examples of honest statuses:

- `RealBinaryExecuted` — the real Blender/Piper/Ffmpeg path ran.
- `NotAvailableDeterministicPlaceholder` — fallback executed; receipt explicitly declares the substitution.
- `RealCognitiveBundleSigned` — CIL produced a real, signed bundle.
- `FrozenScopeNaN` — privacy budget denied the read; output is honestly `NaN`.

Receipts cannot lie because the `Status` field is part of the canonical hash; tampering breaks verification.

## 9. What this discipline buys

A Cinema OS run that obeys every rule above is:

- **Replayable** — same inputs, byte-identical output, on any machine, on any day.
- **Auditable** — every decision has a `Ns`-tagged reason and a counterfactual.
- **Tamper-evident** — any modification to any field of any signed receipt is detectable.
- **Honest** — the Status enum cannot pretend a fallback was the real path.
- **Privacy-safe** — sensitive inputs are gated by an explicit privacy budget.

This is the difference between "we made a movie" and **"we can prove how we made this movie, frame by frame, and replay it identically tomorrow."**
