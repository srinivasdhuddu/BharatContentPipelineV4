# TELUGU VOICE-TRACK RUNBOOK (P2.4)

**Ns:** `cinema.phase2.telugu-voice`
**Schema:** `cinema.voice-track.manifest.v1`
**Parent plan:** `/memories/repo/PHASE_2_SUBPLAN.md` (P2.4 row)
**Language:** N1-Telugu (`te`) — single nativity for Phase-2
**Status:** Contract + trim/pad PLAN math LOCKED. Bytes path = P2.7.

---

## §1 — Per-story per-beat budget matrix (Telugu, N1)

Derived deterministically from
`StoryPromptTemplateMatrix.BeatCount` ÷
`TierRenderBudgetMatrix.{TargetDurationSec, ToleranceSec}`.

| StoryId | Tier | Beats | Total target | Total tol | **Per-beat target** | **Per-beat tol** |
|---------|------|-------|--------------|-----------|---------------------|------------------|
| T01     | A    | 5     | 30.0s        | ±2.0s     | **6.000s**          | **±0.400s**      |
| T02     | A    | 5     | 30.0s        | ±2.0s     | **6.000s**          | **±0.400s**      |
| T03     | A    | 5     | 30.0s        | ±2.0s     | **6.000s**          | **±0.400s**      |
| T04     | B    | 8     | 60.0s        | ±3.0s     | **7.500s**          | **±0.375s**      |
| T05     | B    | 10    | 90.0s        | ±4.0s     | **9.000s**          | **±0.400s**      |
| T06     | B    | 8     | 60.0s        | ±3.0s     | **7.500s**          | **±0.375s**      |
| T07     | C    | 5     | 30.0s        | ±4.0s     | **6.000s**          | **±0.800s**      |
| T08     | C    | 5     | 30.0s        | ±4.0s     | **6.000s**          | **±0.800s**      |
| T09     | C    | 5     | 30.0s        | ±4.0s     | **6.000s**          | **±0.800s**      |
| T10     | C    | 5     | 30.0s        | ±4.0s     | **6.000s**          | **±0.800s**      |
| T11     | C    | 5     | 30.0s        | ±4.0s     | **6.000s**          | **±0.800s**      |
| T12     | C    | 5     | 30.0s        | ±4.0s     | **6.000s**          | **±0.800s**      |
| T13     | C    | 5     | 30.0s        | ±4.0s     | **6.000s**          | **±0.800s**      |

---

## §2 — Trim/pad plan (deterministic, pure-static)

For each beat with observed Sarvam-TTS duration `obs` and per-beat
target `tgt ± tol`:

```
if obs ∈ [tgt - tol, tgt + tol]      → within-band   (trim=0, pad=0)
if obs >  tgt + tol                  → trim-tail     (trim = obs - tgt)
if obs <  tgt - tol                  → pad-silence   (pad  = tgt - obs)
```

Trim and pad are **never both non-zero**. Plan converges the beat
to exactly `tgt` when out-of-band; in-band beats are passed through
unchanged. Reason-string Ns prefix every plan output.

**Worked example — T02 baseline closure (contract level):**
Sarvam natural-pace ≈ 18.0s per beat × 5 beats = 90s observed.
Per-beat target = 6.0s ± 0.4s. Plan per beat: `trim = 18.0 - 6.0
= 12.0s`. After P2.7 wires ffmpeg, total = 5 × 6.0s = 30.0s. ✅

---

## §3 — Operator workflow

1. Generate Telugu narration for the 5/8/10 beats via Sarvam Bulbul
   (existing `SarvamVoiceService`, language=`te`).
2. Measure per-beat duration of returned mp3 chunks.
3. Call `TeluguVoiceBeatBudgetMatrix.Plan(row, beatIndex, observedSec)`
   for each beat. The plan is the contract.
4. (P2.7) Apply ffmpeg trim/pad per plan to assemble final voice mp3.
5. Sign the resulting track with `VoiceTrackManifestReceiptSigner.Sign`
   over the canonical JSON (D=2753, E=17, N=3233 for fixtures).

---

## §4 — Smoke probes

- `dotnet test --filter "FullyQualifiedName~IntegrationTests.Voice.TeluguVoiceBeatBudgetMatrixTests"` → 50+ cases.
- T02 explicit plan probe: every beat plans `trim ≈ 12.0s` at 18s observed.
- T05 podcast probe: 9.0s target ± 0.4s tolerance honoured.

---

## §5 — Wiring (upstream / downstream)

- **Upstream:** P2.1 `TierRenderBudgetMatrix` (total/tolerance),
  P2.2 `StoryPromptTemplateMatrix` (beats).
- **Downstream:** P2.5 motif-resolver per-shot timing,
  P2.7 real Blender render dispatch (ffmpeg trim/pad applied here),
  P2.8 composer wiring.

---

## §6 — Honest Deferrals (Vow-12)

1. **No real Sarvam TTS call** in P2.4. P1.11 wired the HTTP client;
   end-to-end narration → mp3 stitch happens at **P2.7**.
2. **No ffmpeg trim/pad bytes** executed in P2.4. The PLAN is the
   contract; the bytecode application = **P2.7**.
3. **T02 baseline failure does NOT close at P2.4.** P2.4 pins the
   plan that would close it. Genuine closure = **P2.7** when the
   real render path obeys this plan. The earlier sub-plan claim
   "T02 closes at P2.4" was over-optimistic; corrected here.
4. **Single nativity (Telugu)** only. N2..N17 = **Phase 5**.
5. **No multi-speaker** (host/guest split for T05 podcast). The
   plan budgets seconds, not speaker turns. Speaker-aware allocation
   = future work.
6. **Per-beat target is uniform** across beats within a story. A
   length-weighted allocation (long beats get more time) is a
   future refinement; current pin is conservative uniform.

---

## §7 — Triggers (Charter Rule 3 — 2-phrase ritual)

- `brother proceed p2.4 telugu voice`   (authorize — FIRED 2026-05-14)
- `brother lock p2.4 telugu voice done` (ACK — awaiting)

Parent (only when P2.1..P2.12 all ACK'd):
`brother lock phase 2 cinema first done`
