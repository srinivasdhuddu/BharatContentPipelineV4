# Task A39 — Tech-Stack Single-Source-of-Truth Lock — **STACK-SSOT**

> **Scope.** Cross-cutting infrastructure discipline. No phase number — this is a **standing contract** applied across all AIM files and the running codebase.
> **Status:** 0 % — locked. Awaiting brother's `proceed stack-ssot` trigger.
> **Honesty (Law 18):** The Postgres → SQL Server drift discovered 2026-05-23 (corrected in [`05_RUNTIMES.md`](../../BharatCinemaOSAIM/05_RUNTIMES.md) + [`06_TECH_STACK.md`](../../BharatCinemaOSAIM/06_TECH_STACK.md)) proves the AIM docs can silently disagree with the code. This task installs the **mechanical guard** that prevents a recurrence. Until this gate ships, every tech-stack claim in any AIM file is honour-system only.

## 1. Why this exists

Two facts collided on 2026-05-23:
1. [`docker-compose.yml`](../../docker-compose.yml) lines 5-17 deploy SQL Server 2022 (`bharat_sqlserver`).
2. [`05_RUNTIMES.md`](../../BharatCinemaOSAIM/05_RUNTIMES.md) + [`06_TECH_STACK.md`](../../BharatCinemaOSAIM/06_TECH_STACK.md) called the canonical store **PostgreSQL** for an unknown number of revisions.

The discrepancy is the same class as the Mythology-locked lokas bug (caught in BRF Phase 25). **Documentation that disagrees with running code is a defect**, not an inconvenience. A39 ships the mechanical guard.

## 2. Primitives

```yaml
# src/MyBrotherMemory/stack-ssot-v0/stack-manifest.json
{
  "schema": "stack-ssot-v0",
  "fixedUtc": "2026-05-04T12:00:00Z",
  "stores": {
    "canonical_rdbms":      { "name": "SQL Server 2022", "container": "bharat_sqlserver", "image": "mcr.microsoft.com/mssql/server:2022-latest", "port": 1433, "schemas": ["intel","ai","style","timeline"] },
    "cache":                { "name": "Redis 7",        "container": "bharat_redis",     "image": "redis:7-alpine",                                   "port": 6379 },
    "queue":                { "name": "RabbitMQ 3.13",  "container": "bharat_rabbitmq",  "image": "rabbitmq:3.13-management-alpine",                  "port": 5672 },
    "graph":                { "name": "Neo4j",          "container": "bharat_neo4j",     "image": "neo4j:5", "port": 7687, "honest": "planned, not yet deployed — Phase B" },
    "vector":               { "name": "Qdrant",         "container": "bharat_qdrant",    "image": "qdrant/qdrant", "port": 6333, "honest": "planned, not yet deployed — Phase C" }
  },
  "kernel_runtime":         { "name": ".NET 10 / C#",   "honest": "primary deterministic kernel" },
  "orchestration_runtime":  { "name": "Python 3 + FastAPI", "honest": "high-level orchestration + Blender subprocess wrappers" },
  "render_substrate":       { "name": "Blender 5.1 LTS", "honest": "EEVEE-Next + Cycles + GN + Action-Slots + Light-Linking + Sequencer + Compositor; ~30% of total render need" },
  "score_substrate":        { "name": "JUCE + SuperCollider + Pure Data + Faust + STK + FluidSynth", "honest": "BE-10 BSE owns music end-to-end" },
  "tts_substrate":          { "name": "Sarvam AI + AI4Bharat Indic-Parler-TTS + Piper fallback", "honest": "11 languages per Dial 6" },
  "narrator_only_llm":      { "name": "Llama via Ollama + LangGraph", "honest": "narrator only per Law A12; never decision-maker" },
  "manifestHashBlake2b": "…",
  "manifestSignatureRsa": "…"
}
```

`stack-manifest.json` is **the** truth. AIM files and code must match it; mismatch → CI fail.

## 3. The ten verification rules (CI gates)

| # | Rule | Implementation |
|---|------|----------------|
| 1 | `docker-compose.yml` container names ≡ manifest `*.container` | YAML parse + set-equal check |
| 2 | `docker-compose.yml` image refs ≡ manifest `*.image` | YAML parse + string-equal check |
| 3 | No `postgres` / `postgresql` / `npgsql` / `pg_*` token anywhere in `src/**/*.cs` or `BharatCinemaOSAIM/*.md` | grep gate |
| 4 | All `ConnectionStrings__*` env keys reference `Server=sqlserver,1433` | grep + parse |
| 5 | `SqlServer` schemas referenced in code ⊆ manifest `schemas` | grep + set-subset |
| 6 | No reference to `Suno`, `Udio`, `MusicGen`, `Stable Audio`, `AudioCraft`, `Riffusion` in `src/**` (Law 6 hard exclusion) | grep gate — see A40 |
| 7 | No reference to cloud-only TTS providers as primary (Eleven Labs, OpenAI TTS) in `src/**` except as named-fallback | grep gate |
| 8 | No `OpenAI`, `Claude`, `Llama`, `GPT` call site outside `narrator/**` paths (Law A12) | grep gate — see A40 |
| 9 | `Topaz` references removed or behind `[Obsolete("retired by BE-4 BU")]` | grep gate |
| 10 | All `*.md` files in `BharatCinemaOSAIM/` mentioning a store name → match manifest | grep + cross-ref |

## 4. Cross-cutting wiring

| Consumer | Effect |
|----------|--------|
| CI pipeline | `dotnet test --filter "FullyQualifiedName~StackSsot"` runs all ten rules; red on any mismatch |
| Pre-commit hook (optional) | Same rules run locally before commit; offers fix suggestions |
| AIM file authors | Whenever a store name is updated in any AIM file, the manifest must update too (or the gate fails) |
| BRF / Metaphysics / Pipeline phase work | All consume the manifest indirectly — no phase can rename a store without amending the manifest |

## 5. Brother-locked canon slot

`src/MyBrotherMemory/stack-ssot-v0/stack-manifest.json` — brother-signed. Changes require brother's signature. Unsigned manifest ⇒ CI refuses to run stack-ssot tests with reason `cinema.stack.ssot.frozen.no-manifest`.

## 6. Definition of Done

- `stack-manifest.json` exists, brother-signed, RSA-verifies.
- All 10 verification rules implemented as `StackSsotTests` in a dedicated test project.
- CI invokes them on every PR + every push to main.
- Postgres scrub verified: zero hits across `src/**/*.cs` and `BharatCinemaOSAIM/*.md` (the 2026-05-23 corrections covered the AIM side; A39 verifies them and locks them).
- One drift case manually planted (e.g., `PostgreSQL` in a doc comment) → CI fails red with reason `cinema.stack.ssot.drift.postgres-mention`. Revert → CI green.
- Playwright fixture gate `RUN_STACK_SSOT_LOCK=1` green.

## 7. Falsifying gates (`RUN_STACK_SSOT_LOCK=1`)

- **G-SSOT-1** All 10 rules pass on current `main`.
- **G-SSOT-2** Plant `PostgreSQL` mention in a fresh branch → CI red.
- **G-SSOT-3** Plant `Server=postgres,5432` in a connection string → CI red.
- **G-SSOT-4** Plant `Suno` import in any `src/**` file → CI red (Law 6).
- **G-SSOT-5** Tamper `stack-manifest.json` → load refusal `cinema.stack.ssot.tamper-refusal`.
- **G-SSOT-6** Add a new store to `docker-compose.yml` without updating manifest → CI red (asymmetric drift detection).

## 8. Charter compliance

Manifest-driven, signed (Blake2b + RSA D=2753/E=17/N=3233), `Ns = "cinema.stack.ssot"` echoed in every test reason. Pure static rule classes. Law 15: prior AIM revisions stating Postgres are not retroactively deleted — they were corrected by the 2026-05-23 patch with a quarantine note. Law 18: if any rule fails, CI says exactly which store/term/file is drifting; never paraphrased "build error".

## 9. Honest level model

This task claims:
> *A signed manifest of the deployed tech stack + ten mechanical verification rules in CI, such that the AIM documents and the running code can no longer silently disagree about which database, queue, cache, render substrate, or LLM-narrator policy is in use.*

It does **not** claim that the tech stack is *correct* (architecture review is a different concern) or that all listed stores are *deployed* (Neo4j + Qdrant are honestly marked `planned, not yet deployed`). It claims **alignment**, not perfection.

## 10. Dependencies / coupling

- Consumes: [`docker-compose.yml`](../../docker-compose.yml), all `BharatCinemaOSAIM/*.md`, all `src/**/*.cs`, brother-signed manifest.
- Consumed by: every future tech-stack claim in any AIM file, every new service added to docker-compose, every CI run.
- Brother-canon slot: `stack-manifest.json` — gating dependency for the gate itself.
- Sibling task: A40 (hard-exclusion grep gate) implements rules 6-9 in detail; A39 hosts the manifest and rules 1-5, 10.
