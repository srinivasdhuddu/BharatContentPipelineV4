# Task A40 — Law 6 Hard-Exclusion Grep Gate — **HARD-EXCLUSIONS**

> **Scope.** Cross-cutting compliance discipline. Sibling to A39 (Stack-SSOT). Enforces [`06_TECH_STACK.md` §10 Hard Exclusions](../../BharatCinemaOSAIM/06_TECH_STACK.md) at the build level.
> **Status:** 0 % — locked. Awaiting brother's `proceed hard-exclusions` trigger.
> **Honesty (Law 18):** Law 6 currently lives as prose. Prose without a gate is a wish. This task makes Law 6 **mechanically enforceable** — any commit that re-introduces a banned dependency fails CI within seconds.

## 1. Why this exists

[`06_TECH_STACK.md`](../../BharatCinemaOSAIM/06_TECH_STACK.md) bans, by name, eight categories of external systems whose use would silently dissolve Bharat Cinema OS's moat:

1. **AI music generators** — Suno, Udio, MusicGen, AudioCraft, Stable Audio, Riffusion. (Reason: scene-blind autoregressive music; would erase BE-10 BSE differentiation.)
2. **SaaS final video** — Runway, Pika, Sora API, Kling, Hailuo. (Reason: violates IP sovereignty + determinism.)
3. **Cloud-only TTS as primary** — ElevenLabs, OpenAI TTS, Google Cloud TTS as primary path. (Reason: 11-language Bharat priority + offline determinism; OK only as named fallback.)
4. **LLM as narrative brain** — any code path where an LLM **decides** rather than narrates. (Reason: Law A12.)
5. **Black-box video-understanding** — Gemini Vision / SigLIP / CLIP / VideoMAE / V-JEPA in any **decision-making** path. (Reason: BE-11 CCL is the cinematic-comprehension layer; black-box models may only inform, never gate.)
6. **Retired tools** — Topaz Video AI / Real-ESRGAN (retired by BE-4 BU).
7. **Live audience telemetry** — any real-viewer signal feeding the runtime (Reason: compile-time Audience Twin only, per BE-14).
8. **`--force` / `--no-verify` / `--allow-empty` flags in any commit/push script** — Charter Rule 3.

## 2. Primitives

```jsonc
// src/MyBrotherMemory/hard-exclusions-v0/exclusion-list.json
{
  "schema": "hard-exclusions-v0",
  "fixedUtc": "2026-05-04T12:00:00Z",
  "categories": [
    {
      "id": "ai-music-gen",
      "patterns": ["(?i)\\bsuno\\b", "(?i)\\budio\\b", "(?i)\\bmusicgen\\b", "(?i)\\baudiocraft\\b", "(?i)\\bstable[- ]?audio\\b", "(?i)\\briffusion\\b"],
      "scope": ["src/**/*.cs", "src/**/*.py", "*.yml"],
      "allowList": ["docs/**", "BharatCinemaOSAIM/**", "src/MyBrotherMemory/**"]
    },
    {
      "id": "saas-final-video",
      "patterns": ["(?i)\\brunway[- ]?ml\\b", "(?i)\\bpika[- ]?labs\\b", "(?i)\\bopenai.*sora\\b", "(?i)\\bkling[- ]?ai\\b"],
      "scope": ["src/**/*.cs", "src/**/*.py"],
      "allowList": ["BharatCinemaOSAIM/**", "src/MyBrotherMemory/**"]
    },
    {
      "id": "cloud-tts-primary",
      "patterns": ["(?i)\\beleven[- ]?labs\\b", "(?i)openai.*tts", "(?i)cloud.*tts"],
      "scope": ["src/**/*.cs", "src/**/*.py"],
      "namedFallbackOk": true,
      "fallbackMarker": "// LAW-6-FALLBACK-OK"
    },
    {
      "id": "llm-as-decider",
      "patterns": ["(?i)\\b(OpenAi|Claude|Llama|Gpt|Ollama)\\b\\.\\w*(decide|gate|score|rank|choose|pick)"],
      "scope": ["src/**/*.cs"],
      "allowList": ["src/**/Narrator/**", "src/**/Narration/**"]
    },
    {
      "id": "blackbox-vision-decider",
      "patterns": ["(?i)\\b(GeminiVision|SigLip|Clip|VideoMae|VJepa)\\b\\.\\w*(decide|gate|approve|reject)"],
      "scope": ["src/**/*.cs", "src/**/*.py"]
    },
    {
      "id": "retired-upscalers",
      "patterns": ["(?i)\\btopaz[- ]?video[- ]?ai\\b", "(?i)\\breal[- ]?esrgan\\b"],
      "scope": ["src/**/*.cs", "src/**/*.py"],
      "obsoleteMarker": "[Obsolete(\"retired by BE-4 BU\")]"
    },
    {
      "id": "live-audience-telemetry",
      "patterns": ["(?i)live[- ]?audience[- ]?telemetry", "(?i)real[- ]?viewer[- ]?signal"],
      "scope": ["src/**/*.cs"]
    },
    {
      "id": "force-flags",
      "patterns": ["--force", "--no-verify", "--allow-empty"],
      "scope": ["**/*.ps1", "**/*.sh", "Makefile", "*.yml"],
      "allowList": ["**/node_modules/**", "**/.venv/**"]
    }
  ],
  "manifestHashBlake2b": "…",
  "manifestSignatureRsa": "…"
}
```

## 3. The gate

Single pure-static class `HardExclusionGate` running as an `xUnit` test under `RUN_HARD_EXCLUSIONS_LOCK=1`. It:

1. Loads `exclusion-list.json` (refuses if unsigned).
2. For each category, walks `scope` globs minus `allowList` globs.
3. Greps each remaining file against `patterns`.
4. Honors `fallbackMarker` (cloud-TTS allowed *only* on lines tagged `// LAW-6-FALLBACK-OK`).
5. Honors `obsoleteMarker` (retired upscalers allowed *only* on declarations carrying `[Obsolete(...)]`).
6. Emits one violation row per hit: `(category, file, line, snippet, reason)`.
7. Returns red if ≥ 1 violation; green if zero.

All scans are deterministic and seed-free. Reason-trace namespace: `cinema.stack.law6`.

## 4. Cross-cutting wiring

| Consumer | Effect |
|----------|--------|
| CI on every PR + push to main | Runs `HardExclusionGate`; red blocks merge |
| Pre-commit hook (optional) | Same gate runs locally |
| Code reviewers | First check is the gate output, not visual inspection |
| Future task authors | Cannot introduce a banned dependency without amending `exclusion-list.json` first — which requires brother's signature |

## 5. Brother-locked canon slot

`src/MyBrotherMemory/hard-exclusions-v0/exclusion-list.json` — brother-signed. Categories cannot be removed without brother's signature. Adding new patterns is a normal PR (the list is a floor, not a ceiling). Removing a category requires a signed rationale `Law18Note` field on the manifest.

## 6. Definition of Done

- `exclusion-list.json` exists, brother-signed, RSA-verifies.
- `HardExclusionGate` test class compiled and registered in CI.
- All 8 categories scanned on every CI run.
- Current `main` passes all 8 categories (zero violations) — if not, the failures are filed as honest issues, never silenced.
- Plant test: introduce `using Suno;` in a throwaway branch → gate red.
- Plant test: introduce `// LAW-6-FALLBACK-OK var x = new ElevenLabsClient();` → gate green (named fallback exemption works).
- Playwright fixture gate `RUN_HARD_EXCLUSIONS_LOCK=1` green.

## 7. Falsifying gates (`RUN_HARD_EXCLUSIONS_LOCK=1`)

- **G-HEX-1** Current `main` reports zero violations (or honest list of known ones).
- **G-HEX-2** Plant `MusicGen` import in `src/BgmService/` → red within 1 CI minute.
- **G-HEX-3** Plant `--no-verify` in any `.ps1` file → red.
- **G-HEX-4** Plant LLM-decision call site `_llm.Decide(scene)` outside `Narrator/` → red.
- **G-HEX-5** Tampered `exclusion-list.json` → load refusal `cinema.stack.law6.tamper-refusal`.
- **G-HEX-6** Cloud-TTS line **without** `// LAW-6-FALLBACK-OK` → red.
- **G-HEX-7** Topaz reference **without** `[Obsolete(...)]` → red.

## 8. Charter compliance

Pure-static `HardExclusionGate`. Signed canonical-JSON manifest. `Ns = "cinema.stack.law6"` echoed in every violation reason. Rule 3 enforced: the gate itself never uses `--force` to bypass. Law 18: every violation row carries category + file + line + snippet — never "build error".

## 9. Honest level model

This task claims:
> *A signed, mechanical, deterministic gate that prevents Law 6 hard exclusions from re-entering the codebase silently — and prevents them from re-entering *loudly* without brother's signed amendment.*

It does **not** claim that all current code is Law-6-clean (the first run will likely find honest residual violations from older commits; those become explicit cleanup PRs, not silenced). It does not claim taste — banning Suno does not make Bharat's score beautiful; that is BE-10 BSE.

## 10. Dependencies / coupling

- Consumes: brother-signed `exclusion-list.json`, the entire `src/**` tree, all build scripts.
- Consumed by: every PR, every merge to main, every CI run.
- Sibling task: A39 hosts the stack-truth manifest; A40 hosts the exclusion-truth manifest. Both gate CI.
- Brother-canon slot: `exclusion-list.json` — gating.
