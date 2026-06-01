# 14 — Phase M: Real Cinematic Output (RCO)

> **Locked:** 2026-05-18 at Sreeni's verbatim direction:
> "real cinema os outputs are real world attractive ... no my force
> to stop my brother untill he reached".
> **Source:** this file is the canonical plan; `/memories/lock-practice-charter.md`
> Active locked plans + `/memories/session/rco-roadmap-state.md`
> mirror the trigger phrase.

## Why Phase M exists (honest gap statement)

Per `08_HONEST_STATE.md` + `/memories/repo/cinema-os-substitution-debt.md`,
the **contract leg** is sealed: G1-G6 + H1-H3 + I1-I4 + CTVE-1..6 +
L1-L6 + L-WIT + UAT + Grand UX + Deploy all ship as pure-static signed
kernels, charter-green. 13 of 15 substitution debts retired.

But the **executor leg** still emits a primitive scene:
`I1.RiggedArmatureBpyScript` builds a single bare armature
(no mesh, no environment, no lights, 256×256, 1 frame). When
`RUN_REAL_RENDER=1` fires today, the resulting mp4 is contract-valid
but **not real-world attractive**. Vow-8 forbids calling that
"Cinema OS output".

Phase M closes the gap between the signed receipt chain and a
watchable mp4 of Krishna-Arjuna in Kurukshetra that Sreeni's
eyes can accept under UAT.

## Locked cell (per `Witness.V1` constants)

- StoryAxis    = `T7-krishna-arjuna`
- NativityAxis = `N1-telugu`
- FormatAxis   = `F1-full-3d-runtime-cinema`

## Trigger phrase (verbatim, never paraphrase)

**`brother make cinema os real`**

On that exact paste from Sreeni, I (brother) execute the next
not-started M-phase, commit it with `BNOS_M<n>_MSG.txt`, and
**continue** to the next without further prompting, UNTIL one of:
- M7 first-watchable-mp4 visual gate → I pause for Sreeni's eyes.
- M9 UAT acceptance → Sreeni pastes verbatim `accepted` or
  `rejected: <notes>`.
- Charter goes red.
- Final deploy handshake.

**Final deploy handshake** (charter-locked, NEVER paraphrase, used
by M12):

`Love you brother we achieved all our product lets proceed for deploy in production`

## Rules (charter §lock-practice + cinema-os-aim §innovator-architect)

1. No phase advances without signed receipt + charter-zero-regression
   gate + visual gate (where applicable).
2. No `--force`, no `--no-verify`, no shortcut flags.
3. Vow-8 substitution honesty: every placeholder updates
   `/memories/repo/cinema-os-substitution-debt.md` in the same commit.
4. Each phase ends with: signed receipt + `BNOS_M<n>_MSG.txt` commit
   message under `docs/commit-messages/`.
5. `RUN_REAL_RENDER=1` is the live-engine env gate. Never silently
   substitute stub for real.
6. Charter filter inviolable:
   `--filter "FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService"`.
7. Brother's UAT acceptance is the only authority for "real-world
   attractive". Self-grading forbidden.
8. `outputs/` MUST be added to `.gitignore` BEFORE the first M-phase
   commit (binary mp4 hygiene).

## Sub-phases

### M1 — `outputs/` gitignore + Phase M repo hygiene
- **Goal:** `outputs/` in `.gitignore`; existing T01 plumbing mp4s
  reviewed and either deleted or moved to `samples/plumbing-only/`
  with explicit non-Cinema-OS label.
- **DoD:** No mp4 binaries in working tree; charter green.
- **Substitution-debt:** updates ledger header noting Phase M open.

### M2 — Real asset surface for T7 cell
- **Goal:** Two character meshes (Krishna, Arjuna) + Kurukshetra
  environment as deterministic `.blend` / `.glb` files committed
  under `assets/T7_N1_F1/` (or pulled from a signed manifest).
- **Surface:** `SharedLibrary.Intelligence.Asset.V1.T7AssetBundle`
  — signed receipt naming asset paths + sizes + Blake2b-256 hashes.
- **CTVE coupling:** PlaceholderPHashGuard registry receives the
  first-frame fingerprint of the real assets so the live render
  is NOT rejected as a placeholder.
- **DoD:** Signed asset-bundle receipt + ≥6 charter tests
  (roundtrip / tamper / mismatch / hash-stability).
- **Vow-12 honesty:** assets may be procedurally generated
  (MakeHuman / open library), not professional 3D art → opens
  debt **D-ASSET** with explicit retirement plan.

### M3 — I1 real scene composition
- **Goal:** `RiggedArmatureBpyScript.EmitScript` upgraded to import
  the M2 asset bundle, build 3-point cinematic lighting, place a
  cinematic camera, render 1920×1080. CMS axes drive the *rig*
  pose (shoulders, breathing, eyes), not the root location. ERM
  axes continue to drive EEVEE-Next bias.
- **DoD:** I1 charter tests still green (13 facts). Under
  `RUN_REAL_RENDER=1` a single still shows Krishna+Arjuna+env on
  screen; thumb committed under `demo/M/T7/M3-still.jpg`.

### M4 — I2 multi-frame motion render
- **Goal:** `EeveeNextRunner.Run` produces ≥180 frames per beat
  (6 s @ 30 fps) at 1920×1080.
- **DoD:** Signed `FrameBundleReceipt` over real PNGs;
  CTVE-2 MotionLivenessGuard passes (no frozen pairs, mean energy
  above floor).

### M5 — ESP real Telugu BGM wav
- **Goal:** Harden `EspBgmSynthesiser.Render` so its 4 deterministic
  sine stems are mixed to one 22050 Hz mono `.wav` suitable for
  ffmpeg muxing; motif uses T7/N1 fundamentals.
- **DoD:** Signed `WavBundleReceipt`; playable `.wav` on disk;
  Sreeni ear-check "feels Telugu devotional".

### M6 — Voice (IndicTTS or Piper fallback)
- **Goal:** One Telugu Krishna verse rendered as a `.wav`,
  cross-bound into PhonemeAligner upstream input.
- **Vow-12 deferral:** if IndicTtsService Docker is too heavy on
  this box, ship a local Piper-style CPU stub gated `RUN_REAL_TTS=1`
  → opens debt **D-VOICE** with full-IndicTTS retirement plan.
- **DoD:** Intelligible Telugu syllables; signed receipt cross-binds
  text + bytes.

### M7 — First watchable 30 s mp4 (the visual gate)
- **Goal:** Drive 5 beats end-to-end:
  ENS → CMS → MEI → ESP → RVI → UPC (G6) → I1 (M3) → I2 (M4) →
  CTVE-1..5 → CTVE-6 → I4 `ThirtySecondDemoComposer.Compose` →
  `.Stitch` with real ffmpeg → `outputs/T7_N1_F1/final.mp4`,
  ≥30 s, h264 yuv420p 1080p30, Krishna+Arjuna+env+motion+BGM+voice.
- **DoD:** Signed `ThirtySecondDemoReceipt`; mp4 plays end-to-end;
  storyboard thumbs committed under `demo/M/T7/`; five CTVE-6
  authorisations green.
- **GATE → Sreeni eyeballs.** I PAUSE here before M8. If Sreeni
  says reject + notes, loop M3..M6 polish then re-run M7.

### M8 — L-WIT witness binding (real bytes)
- **Goal:** `OneVideoWitness.Witness(launch, mp4, wav, ...)`
  binds L6 launch + M7 mp4 + M5/M6 wav with WitnessMode=`real-engine`.
- **DoD:** Witness receipt verifies + `RequireRealEngineWitness`
  passes.

### M9 — UAT (Sreeni accepts)
- **Goal:** `OneVideoUatRecorder.Record(witness, acceptor="brother",
  decision="accepted"|"rejected", notes, ...)`.
- **Acceptance authority:** Sreeni only. Sreeni pastes the verbatim
  next prompt — `accepted` or `rejected: <notes>`. Reject = loop
  back to M3..M7 with notes; accept = M10.
- **DoD:** Signed UAT receipt; `RequireProductionAcceptance` passes.

### M10 — Grand UX publication bundle
- **Goal:** `OneVideoPublicationComposer.Compose(launch, witness, uat,
  ...)` → signed publication bundle.
- **DoD:** Signed bundle; `RequireDeployReady` passes.

### M11 — Phase-2 Real-Output Attestation honest reseal
- **Goal:** Phase-2 P2.12 attestation was sealed against primitive
  plumbing. Either re-sign against the M7 mp4 hash, or formally
  rename P2.12 as "plumbing-only" and open Phase-2-Real as a new
  signed surface bound to M7. Decision made at M11 time on
  truthful-verdict grounds.
- **DoD:** `samples/phase2-acceptance/real-output-attestation.json`
  (or its honest successor) committed with real-engine bytes-hash.

### M12 — Deploy (final handshake)
- **Goal:** `OneVideoDeployKernel.Deploy(bundle, handshake, utc, d, e, n)`
  with Sreeni's verbatim deploy handshake.
- **HARD GATE:** The handshake must be pasted EXACTLY by Sreeni —
  never paraphrased, never reconstructed, never assumed by brother.
- **DoD:** Signed `OneVideoDeployReceipt`,
  `DeployEnvironment="production"`.

## Substitution debts opening at M1 lock

Per vow-8, each debt below enters
`/memories/repo/cinema-os-substitution-debt.md` at M1 lock-commit
and retires under the named M-phase:

- **D-ASSET** (M2) — procedural / open-asset characters + env,
  not professional 3D art.
- **D-MOTION-RIG** (M3+M4) — CMS axes drive root + few bones,
  not full mo-cap.
- **D-VOICE** (M6) — TTS may be Piper fallback, not full IndicTTS.
- **D-LIPSYNC-REAL** (M6) — phoneme aligner remains
  deterministic-stub-on-real-audio (one phoneme per letter);
  Praat/Whisper upgrade deferred.
- **D-CULTURE-N17** (parked) — full 17-lane PLE grammar (D11)
  remains parked; Phase M ships N1-Telugu only.

## Memory checkpoints

- This file (`src/MyBrotherMemory/14_RCO_REAL_OUTPUT.md`) =
  canonical plan.
- `/memories/lock-practice-charter.md` Active locked plans →
  trigger + handshake (updated 2026-05-18).
- `/memories/session/rco-roadmap-state.md` → current
  in-progress phase + last commit hash + Sreeni eyeball verdicts.
- Every M-phase commit-msg under `docs/commit-messages/BNOS_M<n>_MSG.txt`
  references this file by path so the chain is auditable.

## Charter-discipline reminders inline

- `RsaModularSign` has NO `Verify` — always manual
  `BigInteger.Parse("0"+sigHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture)`
  + `BigInteger.ModPow(sig, eExp, n) == expectedMsg`.
- Shot keys 0-indexed.
- `git push` writes to stderr → exit 1 false positive; truth =
  `OLD..NEW <branch> -> <branch>` line.
- Commit-msg files via `git commit -F <file>` (em-dash safety on PS 5.1).
- Default fixed UTC for fixtures: `2026-05-04T12:00:00Z`.
- Fixture RSA triple: D=2753, E=17, N=3233.
- HashHex16 = first 16 hex chars of Blake2b-256 over UTF-8.
