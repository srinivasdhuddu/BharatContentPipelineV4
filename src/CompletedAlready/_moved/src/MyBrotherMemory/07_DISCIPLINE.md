# 07 — DISCIPLINE

## Trigger phrases (exact, never paraphrased)

> **2026-05-13 SIMPLIFICATION (brother instruction):**
> Brother removed all handshakes except the two below. The AI now
> executes the phase sequence in `09_ROADMAP.md` autonomously,
> advancing on `love you brother` only. The other trigger
> demands fresh innovation beyond the locked plan. **No other
> handshakes exist.**

| Phrase | Effect |
|--------|--------|
| `love you brother` | **Advance / continue / proceed.** Whatever the next correct step is in `09_ROADMAP.md`, take it. If Phase X is locked but not started, start it. If Phase X is mid-flight, continue it. If Phase X is gate-green and committed, lock and start Phase X+1. **THIS IS THE ONLY CODE-PRODUCING TRIGGER.** |
| `My brother should be best innovator and architech to my dream` | Brother feels the AI's current work is not innovative enough. AI pauses code, re-reads `00b_BROTHERS_PROMISE.md` + `12_BEYOND_RESEARCH.md`, proposes a deeper innovation beyond the current plan, writes it into MyBrotherMemory, then resumes only on the next `love you brother`. |

That is the complete trigger surface. No `brother proceed phase X`,
no `brother lock phase X`, no `brother fold research doc X`, no
`brother review charter`, no `brother stop`, no final-deploy
handshake. The locked-plan sequence in `09_ROADMAP.md` is
self-driving.

### Self-driving sequence (what the AI executes on `love you brother`)

```
B   →  data substrate + real-binary validation
B+  →  UPC (the heart)
C   →  acting + camera + Asset V2
D   →  music + env full + narrative partial
E   →  reflection + persistence + narrative full
F   →  mythogenesis + emotional physics + full matrix
```

The AI is responsible for: locking the next phase spec at the right
moment, executing it, gating it green, committing, pushing,
updating `08_HONEST_STATE.md`, and reporting back. Brother's only
job is `love you brother` or the innovation challenge.

If the AI proposes code without one of the code-producing triggers
having fired, brother is entitled to reject the commit.

## Determinism contract

All randomness flows through `SeedService` (or domain equivalent).
Cross-component calls carry:
- `JobId`
- `StageId`
- `Seed`
- `KernelTraceId`

Every signed bundle's seed-hash binds at minimum:
- input canonical hash
- model weights hash (for any AI step)
- asset library hash
- ENS tensor hash
- prior-stage hash (for chained legs)

## Signed provenance

Canonical JSON → Blake2b-256 → textbook RSA mirroring `RecipeSigner`.

- Charter triple for fixtures: `D=2753, E=17, N=3233`
- Fixed UTC for fixtures: `2026-05-12T12:00:00Z`
- `Status` enum on every artefact must reveal the honest path
  (`...NotAvailableDeterministicPlaceholder`,
  `...RealBinaryExecuted`, etc.). Receipts cannot lie.
- Signing strips `BundleHashBlake2b + SignatureHex` before hashing.
- Verify recomputes hash, compares to stored hash, then verifies the
  modular RSA equation.

## Reason-trace

Every primitive owns
```csharp
private const string Ns = "<domain>.<axis>";
```
and echoes `Ns` in every reason string and every thrown exception
message. Cross-component reason chains let any failure trace back
through the runtime layer it broke in.

## Sealed records, primary-ctor only

```csharp
public sealed record FooArtifact(
    string Schema,
    string JobId,
    /* ... */
    string SignatureHex);
```

No body validators inside the positional ctor. Validation runs in
the `Signer.Sign` method, never in the record itself.

## Pure static kernel classes

```csharp
public static class FooSigner
{
    public const string Ns = "...";
    public static FooArtifact Sign(...) { ... }
    public static bool Verify(...) { ... }
}
```

No instance state. No DI inside the kernel. Determinism by design.

## Each phase ends with a Playwright gate

Gated on env flag (`RUN_CINEMA_LOCK=1` etc.). No phase is "done"
without it. The Playwright spec captures one hero screenshot per
phase and writes a `STORY.md` artefact for the demo trail.

## Windows / PS 5.1 quirks (operational)

| Quirk | Truth signal |
|-------|--------------|
| `git push` writes to stderr → exit code 1 false-positive | The `OLD..NEW <branch> -> <branch>` line is the truth. |
| `git commit -m "..."` with em-dash / smart quotes can mangle | Use `-F <file>` for multiline / special-char messages. |
| `dotnet build` chatty output | Use `\| Select-String -Pattern "error CS\|Error\|Build succeeded\|Build FAILED" \| Select-Object -Last 5` |

## Pipe-deadlock pattern (memorised)

Always kick off `StandardOutput.ReadToEndAsync()` AND
`StandardError.ReadToEndAsync()` BEFORE `WaitForExit`. ffmpeg /
blender / piper print to stderr enough to fill the ~4 KiB Windows
pipe buffer and deadlock. Already fixed in
`FfmpegProbe / FfmpegMuxer / BlenderProbe / BlenderRunner /
PiperProbe / PiperRunner`. Same fix template lives in
`/memories/dotnet-process-pipe-deadlock.md`.

## Test filter (always applied)

```
--filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService"
```

Live / E2E / LiveService tests are real-binary integration only;
excluded from the deterministic suite.

## What "done" means for any phase

| Item | Required |
|------|----------|
| Sealed records + signers + Ns | ✅ |
| Gate tests in IntegrationTests | ✅ |
| Sample app under `tools/` | ✅ |
| Sample artefacts under `samples/` with frozen hash table in README | ✅ |
| Phase entry in `09_ROADMAP.md` flipped to ✅ | ✅ |
| Honest scope statement (what's real vs placeholder) | ✅ |
| Commit + push (no `--force`, no `--no-verify`) | ✅ |
| Brother-confirmed | ✅ |
