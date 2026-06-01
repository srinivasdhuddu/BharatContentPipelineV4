using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace BharatHarness.Scenarios;

/// <summary>HARNESS.6 — central registry of every built-in <see cref="IScenario"/>.</summary>
public static class ScenarioRegistry
{
    public static readonly ImmutableArray<IScenario> All =
    [
        new S01_SlideshowHappyPath(),
        // P-CLEAN S10 (2026-05-30): S02_Cinematic25DHappyPath dusted alongside
        // the Parallax2_5DEngine / RealParallax2_5DEngine it exercised. A
        // replacement S02_RealThreeDHappyPath will land in N20 Phase E over
        // the Rpr.V1 universal render engine.
        new S03_AssetReuseHit(),
        new S04_RabbitMqDlqRecovery(),
        new S05_SqlDownReadyzRed(),
        new S06_Perf(),
        new S07_Adaptive(),
        new S08_Conductor(),
    ];

    public static IScenario? FindById(string id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, System.StringComparison.OrdinalIgnoreCase));

    public static IEnumerable<string> Ids => All.Select(s => s.Id);
}
