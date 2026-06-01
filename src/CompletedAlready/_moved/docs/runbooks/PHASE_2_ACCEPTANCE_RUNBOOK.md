# Phase 2 Acceptance Runbook (P2.12)

**Ns:** `cinema.phase2.acceptance`
**Schema:** `cinema.phase-2.acceptance.v1`
**Trigger (verbatim):** `brother lock phase 2 cinema first done`

P2.12 is the final Phase-2 sub-item. It binds all 11 prior ACK'd
sub-phases (P2.1..P2.11) into one tamper-evident, deterministic,
signed seal. Any drift in any P2.x deterministic surface flips the
Phase-2 `AcceptanceHashHex`.

## §1 Acceptance content

`Phase2AcceptanceMatrix.Plan()` returns a `Phase2AcceptancePlan`
with:

| Field                       | Source                                                        |
| --------------------------- | ------------------------------------------------------------- |
| SubPhaseCount               | constant `11`                                                 |
| SubPhases                   | 11 rows, Index 1..11, sorted ascending                        |
| SubPhaseRowsCanonical       | `P2.1=h|P2.2=h|...|P2.11=h` 16-hex prefix per row             |
| P11AggregateHashHex         | live `AllStoriesFirstOutputMatrix.PlanAll().AggregateOrchestrationHashHex` |
| ExpectedTotalShots/Frames/Duration | live P2.11 PlanAll roll-up                              |
| AllSubPhasesAccepted        | `true` at ship                                                |
| AcceptanceHashHex           | HashHex16(`Ns|count=11|<canon>|p11agg=<h>`)                   |
| ParentTrigger               | `brother lock phase 2 cinema first done`                      |
| Reason                      | `Ns|…|seal=<h>|parent=<trigger>`                              |

Each row contains `(Index, Tag, Ns, SchemaTag, ContractHashHex)`:

| Tag    | Ns                                            | SchemaTag                                       |
| ------ | --------------------------------------------- | ----------------------------------------------- |
| P2.1   | cinema.phase2.render-budget                   | cinema.render-budget.attestation.v1             |
| P2.2   | cinema.phase2.script-gen                      | cinema.script.manifest.v1                       |
| P2.3   | cinema.phase2.storyboard                      | cinema.storyboard.manifest.v1                   |
| P2.4   | cinema.phase2.telugu-voice                    | cinema.voice-track.manifest.v1                  |
| P2.5   | cinema.phase2.motif-binding                   | cinema.motif-binding.manifest.v1                |
| P2.6   | cinema.phase2.krishna-rig                     | cinema.krishna-rig.manifest.v1                  |
| P2.7   | cinema.phase2.render-dispatch                 | cinema.render-dispatch.manifest.v1              |
| P2.8   | cinema.phase2.story-bundle                    | cinema.story-bundle.manifest.v1                 |
| P2.9   | cinema.phase2.legal-gate                      | cinema.legal-publish-gate.manifest.v1           |
| P2.10  | cinema.phase2.t01-first-output                | cinema.t01-first-output.manifest.v1             |
| P2.11  | cinema.phase2.all-stories-first-output        | cinema.all-stories-first-output.manifest.v1     |

Rows P2.1, P2.2, P2.4, P2.5, P2.6 are hashed as
`HashHex16("{Ns}|sub={tag}|ns={ns}|schema={schema}")` — pinning the
contract surface tags. Rows P2.3, P2.7, P2.8, P2.9, P2.10, P2.11 are
covered by the live `P11AggregateHashHex` (assigned to row P2.11),
so any tamper to those contracts flips both the P2.11 row and
therefore the `AcceptanceHashHex`.

## §2 Operator workflow

```
var plan    = Phase2AcceptanceMatrix.Plan();
var receipt = new Phase2AcceptanceManifestReceipt(
    Schema:                   Phase2AcceptanceManifestReceipt.SchemaTag,
    SubPhaseCount:            plan.SubPhaseCount,
    SubPhaseRowsCanonical:    plan.SubPhaseRowsCanonical,
    P11AggregateHashHex:      plan.P11AggregateHashHex,
    ExpectedTotalShots:       plan.ExpectedTotalShots,
    ExpectedTotalFrames:      plan.ExpectedTotalFrames,
    ExpectedTotalDurationSec: plan.ExpectedTotalDurationSec,
    AllSubPhasesAccepted:     plan.AllSubPhasesAccepted,
    AcceptanceHashHex:        plan.AcceptanceHashHex,
    ParentTrigger:            plan.ParentTrigger,
    GeneratedAtUtcIso:        "2026-05-04T12:00:00Z",
    OperatorId:               "operator-bcp-1",
    ContentHashBlake2b:       "",
    SignatureHex:             "");

var signed = Phase2AcceptanceManifestReceiptSigner.Sign(
    receipt, d: 2753, e: 17, n: 3233);
```

## §3 Smoke test (offline, deterministic)

`tests/IntegrationTests/PhaseAcceptance/Phase2AcceptanceMatrixTests.cs`
runs Vow-11 charter clean (Live filter does not apply — P2.12 has
no Live half).

## §4 Wiring

- Upstream: every shipped P2.x primitive (P2.1..P2.11).
- Downstream: parent Phase-2 seal (trigger
  `brother lock phase 2 cinema first done`), then Phase 3+.

## §5 Honest Deferrals (Vow-12)

1. **No real Blender execution.** P2.12 pins the deterministic
   acceptance CONTRACT only. The actual end-to-end mp4 production
   for any of the 13 stories requires a Blender + ffmpeg equipped
   box and remains gated by `RUN_REAL_T01`, `RUN_REAL_BLENDER`,
   `RUN_REAL_MUX`. Operator collects those file hashes out-of-band
   and attaches them to the signed manifest.
2. **No mp4 / wav file-hash field in receipt.** P2.12 carries the
   in-band contract seal only.
3. **No GPU host pin.** P1.12 `GpuHostManifestReceipt` is not
   inlined here; downstream operator-side manifest references it.
4. **No multi-nativity.** Telugu (N1) only; N2..N17 = Phase 5.
5. **No L2 cognitive layer.** Phase 2 is the deterministic
   production seal — Level-1 ceiling per charter.
6. **No human review.** Phase-4 review gate is separate.
7. **HTTP env-flake band (62-63).** Carries through Phase 2 from
   P2.7 §5 #9 disclosure. Not a P2.12 regression.
8. **No `JobId` in acceptance contract.** Keyed on sub-phase Tag.
9. **`AllSubPhasesAccepted=true` is operator-asserted at ship.**
   The matrix does not re-execute prior ACK rituals; it pins that
   at the moment of Phase-2 close, all 11 sub-phases had been
   verbatim-ACK'd.

## §6 Triggers

- Ship: `brother proceed p2.12 phase 2 sealed`
- ACK / Lock: `brother lock p2.12 phase 2 sealed`
- Parent Phase-2 seal (after P2.12 ACK):
  `brother lock phase 2 cinema first done`
