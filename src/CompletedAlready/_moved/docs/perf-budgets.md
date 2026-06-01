# Performance Budgets — Bharat Content Pipeline V3

> **Locked.**  Budgets defined here are the contract that `tests/Harness/Scenarios/S06_Perf.cs`
> + the BenchmarkDotNet projects under `tests/Benchmarks/` enforce.  Tightening a
> budget is allowed without ceremony; loosening one requires a tracker §9 row + a
> matching ADR if the loosening is permanent.

## 1 · Budgets per pipeline stage

All budgets target an **11-minute audio job**, the master content unit declared by
`docs/data-model.md` § "ChannelVariantMap".  Shorts/Reels variants inherit the same
budget at 1/10th scale.

| Stage                       | Render mode               | Budget (p95)         | Metric source                                      |
|-----------------------------|---------------------------|----------------------|----------------------------------------------------|
| ScriptGenerate              | *all*                     | **18 s**             | OpenTelemetry `bharat.job.stage.duration{stage="script"}` |
| Translate                   | *all* (per language)      | **8 s**              | `bharat.job.stage.duration{stage="translate"}`     |
| VoiceTts                    | *all*                     | **20 s** / 11 min audio | `bharat.job.stage.duration{stage="voice"}`      |
| ImageGen (single image)     | *all*                     | **12 s**             | `bharat.asset.gen.cost.usd` paired with stage timer |
| AudioMix                    | *all*                     | **15 s**             | `bharat.job.stage.duration{stage="audio_mix"}`     |
| RenderSlideshow             | Slideshow                 | **3 min**            | `bharat.job.stage.duration{stage="render",mode="slideshow"}` |
| RenderParallax2_5D          | Parallax2_5D              | **12 min**           | `bharat.job.stage.duration{stage="render",mode="parallax"}` |
| RenderBlenderParametric     | BlenderParametric         | **35 min** (p50)     | `bharat.job.stage.duration{stage="render",mode="animated"}` |
| RenderBlenderAutoDirected   | BlenderAutoDirected       | **55 min** (p50)     | `bharat.job.stage.duration{stage="render",mode="iconic"}` |
| Review                      | *all*                     | **30 s**             | `bharat.job.stage.duration{stage="review"}`        |
| Upload                      | *all*                     | **45 s** (per channel) | `bharat.job.stage.duration{stage="upload"}`      |

Aggregate **end-to-end** budgets (longest concurrent path):

| Render mode               | E2E budget | Cost ceiling (per ADR-0002 RenderModeCapabilities) |
|---------------------------|-----------:|----------------------------------------------------|
| Slideshow                 | **6 min**  | $0.05 / min                                         |
| Parallax2_5D              | **18 min** | $0.18 / min                                         |
| BlenderParametric         | **45 min** | $0.55 / min                                         |
| BlenderAutoDirected       | **75 min** | $0.85 / min                                         |

## 2 · Hot-path micro-budgets (BenchmarkDotNet)

Locked in `tests/Benchmarks/`; CI fails if a PR regresses a benchmark by >20 %
on the same SKU baseline.

| Bench class                    | Operation                                        | Budget (mean)  |
|--------------------------------|--------------------------------------------------|---------------:|
| `RenderIRCompilerBench`        | Compile a 60-scene IR plan → render graph        | **≤ 12 ms**    |
| `LandmarkMorphBench`           | Interpolate 478 face landmarks across 24 keys    | **≤ 6 ms**     |
| `PhonemeMicroMotionBench`      | Parse 2 000 phoneme tokens → per-frame mouth IR  | **≤ 4 ms**     |
| `ClipCosineBench`              | 10 000-vector cosine top-k=8 search              | **≤ 9 ms**     |

## 3 · Caching budgets (PERF.3)

| Cache                       | Hit-rate floor | TTL          |
|-----------------------------|---------------:|--------------|
| Script-prompt cache         | **≥ 35 %**     | 7 d          |
| Translation cache (per pair)| **≥ 60 %**     | 30 d         |
| Image-gen cache (CLIP-keyed)| **≥ 25 %**     | 14 d         |
| BGM-mood selection cache    | **≥ 80 %**     | 365 d        |

## 4 · RabbitMQ tuning (PERF.5)

| Consumer profile | Prefetch | Notes                                              |
|------------------|---------:|----------------------------------------------------|
| CPU-bound        |     **1**| Render workers, Blender producers                  |
| IO-bound         |    **16**| Asset-resolver, audit-evaluator, REST proxies      |
| Burst/IO-mix     |     **8**| Default fall-back when label missing               |

Publisher confirms are batched (max **64** pending or **250 ms** flush).

## 5 · Frontend bundle budgets (PERF.6)

`client/angular.json → projects.bharat-dashboard.architect.build.configurations.production.budgets`

| Type                       | Warning  | Error     |
|----------------------------|---------:|----------:|
| `initial`                  | **350 kB** | **500 kB** |
| `anyComponentStyle`        |     4 kB |      8 kB |
| `lazyChunk` (per feature)  |   200 kB |    400 kB |

## 6 · CI enforcement

* `tests/Harness/Scenarios/S06_Perf.cs` runs Slideshow + Cinematic2_5D + asset-reuse
  paths against mocks, records elapsed per stage, and asserts every value ≤ the
  corresponding budget above.
* `tests/IntegrationTests/PerfBudgetsLintTests.cs` parses **this file**'s tables
  on every PR and asserts every locked stage row is present + numerically
  parseable — guards against silent budget deletion.
* `.github/workflows/frontend-perf.yml` runs `tools/PerfFrontend/check-bundle.mjs`
  after `npm run build` and fails when production-bundle size exceeds the table
  in §5.
* `infra/perf/SMOKE.md` is the manual run-book for PERF.7.
