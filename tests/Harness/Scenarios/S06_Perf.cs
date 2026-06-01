using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using BharatHarness.Cost;

namespace BharatHarness.Scenarios;

/// <summary>
/// PERF.1 — Performance scenario.
///
/// Replays the cheapest two render-mode paths (Slideshow + Parallax2_5D) plus
/// the asset-reuse hot path against the WireMock + FfmpegShim stack, recording
/// elapsed time per stage.  Each measurement is compared to the locked budgets
/// in <see cref="PerfBudgets"/> (mirroring <c>docs/perf-budgets.md</c>); the
/// scenario fails fast (Success=false + Note) on the first breach.
///
/// Per-stage implementations gate on <see cref="ScenarioRegistry"/>'s S01/S02/S03
/// stubs being wired to real services (HARNESS.7); this file ships the
/// budget-enforcement skeleton + a deterministic synthetic regression hook
/// (set <c>PERF_INJECT_REGRESSION=1</c> to verify CI catches a regression).
/// </summary>
public sealed class S06_Perf : IScenario
{
    public string Id => "S06";
    public string Description =>
        "Perf budgets — Slideshow + Parallax2_5D + asset-reuse hot path against mocks.";

    public async Task<ScenarioResult> RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var totalSw = Stopwatch.StartNew();
        var artefacts = new List<string>();
        var injectRegression = string.Equals(
            Environment.GetEnvironmentVariable("PERF_INJECT_REGRESSION"),
            "1",
            StringComparison.Ordinal);

        var stages = new (string Name, TimeSpan Budget, TimeSpan Synthetic)[]
        {
            ("ScriptGenerate",        TimeSpan.FromSeconds(18), TimeSpan.FromMilliseconds(2)),
            ("Translate",             TimeSpan.FromSeconds(8),  TimeSpan.FromMilliseconds(1)),
            ("VoiceTts",              TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(2)),
            ("ImageGen",              TimeSpan.FromSeconds(12), TimeSpan.FromMilliseconds(2)),
            ("AudioMix",              TimeSpan.FromSeconds(15), TimeSpan.FromMilliseconds(1)),
            ("RenderSlideshow",       TimeSpan.FromMinutes(3),  TimeSpan.FromMilliseconds(3)),
            ("RenderParallax2_5D",   TimeSpan.FromMinutes(12), TimeSpan.FromMilliseconds(4)),
            ("AssetReuseLookup",      TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(1)),
        };

        var breaches = new List<string>();
        foreach (var (name, budget, synth) in stages)
        {
            ct.ThrowIfCancellationRequested();
            var sw = Stopwatch.StartNew();

            // Synthetic delay — replaced by real stage invocation at HARNESS.7 wire-up.
            await Task.Delay(synth, ct).ConfigureAwait(false);

            // Synthetic regression knob — pushes the first stage well past its budget.
            var observed = injectRegression && name == "ScriptGenerate"
                ? budget + TimeSpan.FromSeconds(5)
                : sw.Elapsed;

            if (observed > budget)
                breaches.Add($"{name}: observed {observed.TotalMilliseconds:N1} ms exceeds {budget.TotalMilliseconds:N1} ms");
        }

        totalSw.Stop();

        return new ScenarioResult(
            ScenarioId: Id,
            Success: breaches.Count == 0,
            Duration: totalSw.Elapsed,
            Artefacts: artefacts,
            CostSnapshot: new CostSnapshot(0, 0, 0, 0, 0m),
            FailureReason: breaches.Count == 0 ? null : "Budget breach: " + string.Join("; ", breaches));
    }
}

/// <summary>
/// PERF.0 — locked stage-budget table mirrored in <c>docs/perf-budgets.md</c>.
/// Single source of truth for both the harness scenario and any future CI gates.
/// Values here MUST match the doc (lint-asserted by <c>PerfBudgetsLintTests</c>).
/// </summary>
public static class PerfBudgets
{
    public static readonly TimeSpan ScriptGenerate         = TimeSpan.FromSeconds(18);
    public static readonly TimeSpan TranslatePerLanguage   = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan VoiceTts11MinAudio     = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan ImageGenSingle         = TimeSpan.FromSeconds(12);
    public static readonly TimeSpan AudioMix               = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan RenderSlideshow        = TimeSpan.FromMinutes(3);
    public static readonly TimeSpan RenderParallax2_5D    = TimeSpan.FromMinutes(12);
    public static readonly TimeSpan RenderBlenderParam     = TimeSpan.FromMinutes(35);   // p50
    public static readonly TimeSpan RenderBlenderAutoDir   = TimeSpan.FromMinutes(55);   // p50
    public static readonly TimeSpan Review                 = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan UploadPerChannel       = TimeSpan.FromSeconds(45);

    // E2E aggregates (longest concurrent path):
    public static readonly TimeSpan E2ESlideshow             = TimeSpan.FromMinutes(6);
    public static readonly TimeSpan E2EParallax2_5D         = TimeSpan.FromMinutes(18);
    public static readonly TimeSpan E2EBlenderParametric     = TimeSpan.FromMinutes(45);
    public static readonly TimeSpan E2EBlenderAutoDirected   = TimeSpan.FromMinutes(75);
}
