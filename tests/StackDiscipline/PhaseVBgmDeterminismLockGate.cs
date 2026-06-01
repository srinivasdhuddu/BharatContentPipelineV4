// Bharat Cinema OS · Phase V · BGM determinism lock gate.
//
// Pins the contract of SharedLibrary.Intelligence.Bgm.V1.DeterministicBgmPicker
// and the two call-site refactors that retired `Random.Shared.Next(...)` from
// the BGM selection path:
//
//   src/BgmService/Services/LocalMusicLibraryService.cs (TrackId + selection)
//   src/BgmService/Controllers/BgmSelectController.cs   (selection)
//
// Falsifying tests (G-PHV1-1..8):
//   1. Env flag + Ns pinned.
//   2. Same (pool, seedKey) -> identical pick across 1000 invocations.
//   3. SeedKey order matters: ("a","b") seed != ("b","a") seed.
//   4. Distribution coverage: 100 distinct seeds over a 7-item pool hit
//      ≥4 distinct elements (cheap proof the picker isn't constant).
//   5. Pool order does NOT affect the pick (OrdinalIgnoreCase sort inside).
//   6. Empty pool -> InvalidOperationException with Ns-prefixed Reason.
//   7. Empty seed key -> ArgumentException with Ns-prefixed Reason.
//   8. Repo grep: zero `Random.Shared` / `new Random(` occurrences in
//      src/BgmService/ outside of comments referencing Phase V retirement.
//
// Env flag = "RUN_PHASE_V_BGM_DETERMINISM_LOCK".
// Reason-trace Ns = "phase-v.bgm.determinism.lock".

namespace StackDiscipline.PhaseV;

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Bgm.V1;
using Xunit;

public sealed class PhaseVBgmDeterminismLockGate
{
    public const string Ns      = "phase-v.bgm.determinism.lock";
    public const string EnvFlag = "RUN_PHASE_V_BGM_DETERMINISM_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static readonly string[] FixturePool =
    {
        "indianculture_devotional_001.mp3",
        "indianculture_devotional_002.mp3",
        "indianculture_devotional_003.mp3",
        "indianculture_meditative_001.mp3",
        "indianculture_meditative_002.mp3",
        "indianculture_uplifting_001.mp3",
        "indianculture_uplifting_002.mp3",
    };

    // ─── G-PHV1-1 : env flag + Ns + picker Ns pinned ──────────────────
    [Fact]
    public void G_PHV1_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_V_BGM_DETERMINISM_LOCK");
        Ns.Should().Be("phase-v.bgm.determinism.lock");
        DeterministicBgmPicker.Ns.Should().Be("cinema.bgm.deterministic.picker");
    }

    // ─── G-PHV1-2 : same (pool, seed) -> identical pick (1000×) ───────
    [Fact]
    public void G_PHV1_2_same_inputs_same_pick_1000x()
    {
        if (!Active) return;
        var seedKey = DeterministicBgmPicker.SeedKey("indianculture", "devotional", "30");
        var first   = DeterministicBgmPicker.Pick(FixturePool, seedKey);
        for (int i = 0; i < 1000; i++)
        {
            DeterministicBgmPicker.Pick(FixturePool, seedKey)
                .Should().Be(first, DeterministicBgmPicker.Reason($"non-deterministic-pick-at-iter={i}"));
        }
    }

    // ─── G-PHV1-3 : seed-key facet order matters ──────────────────────
    [Fact]
    public void G_PHV1_3_seed_key_facet_order_matters()
    {
        if (!Active) return;
        var ab = DeterministicBgmPicker.SeedKey("alpha", "beta");
        var ba = DeterministicBgmPicker.SeedKey("beta",  "alpha");
        ab.Should().NotBe(ba, DeterministicBgmPicker.Reason("seed-key-must-encode-order"));
    }

    // ─── G-PHV1-4 : distribution coverage (≥4 distinct picks of 7) ────
    [Fact]
    public void G_PHV1_4_distribution_covers_at_least_four_distinct_elements()
    {
        if (!Active) return;
        var distinct = Enumerable.Range(0, 100)
            .Select(i => DeterministicBgmPicker.Pick(FixturePool,
                DeterministicBgmPicker.SeedKey("niche-" + i, "mood-" + (i % 5))))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        distinct.Should().BeGreaterOrEqualTo(4,
            DeterministicBgmPicker.Reason($"distribution-coverage-too-narrow|distinct={distinct}/7"));
    }

    // ─── G-PHV1-5 : pool order doesn't affect pick (OrdinalIgnoreCase) ─
    [Fact]
    public void G_PHV1_5_pool_order_does_not_affect_pick()
    {
        if (!Active) return;
        var seedKey = DeterministicBgmPicker.SeedKey("indianculture", "devotional", "30");
        var sortedPick   = DeterministicBgmPicker.Pick(FixturePool, seedKey);
        var reversedPool = FixturePool.Reverse().ToArray();
        var reversedPick = DeterministicBgmPicker.Pick(reversedPool, seedKey);
        reversedPick.Should().Be(sortedPick,
            DeterministicBgmPicker.Reason("caller-pool-order-must-not-leak-into-pick"));
    }

    // ─── G-PHV1-6 : empty pool throws with Ns-prefixed reason ─────────
    [Fact]
    public void G_PHV1_6_empty_pool_throws()
    {
        if (!Active) return;
        Action act = () => DeterministicBgmPicker.Pick(Array.Empty<string>(), "seed");
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.bgm.deterministic.picker*empty-pool*");
    }

    // ─── G-PHV1-7 : empty seed key throws with Ns-prefixed reason ─────
    [Fact]
    public void G_PHV1_7_empty_seed_key_throws()
    {
        if (!Active) return;
        Action act = () => DeterministicBgmPicker.Pick(FixturePool, "");
        act.Should().Throw<ArgumentException>()
            .WithMessage("*cinema.bgm.deterministic.picker*empty-seed-key*");
    }

    // ─── G-PHV1-8 : zero Random.* / new Random( in src/BgmService/ ────
    // Whole-word match. Comments in DeterministicBgmPicker.cs and the
    // call-site files may say the WORDS "Random" but never the bare
    // expression "Random.Shared." or "new Random(".
    [Fact]
    public void G_PHV1_8_zero_random_calls_remain_in_bgm_service()
    {
        if (!Active) return;
        var srcRoot = ResolveRepoFolder("src/BgmService");
        Directory.Exists(srcRoot).Should().BeTrue(
            DeterministicBgmPicker.Reason("bgm-service-folder-missing"));

        var offending = Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => File.ReadAllLines(f)
                .Select((line, i) => (File: f, LineNumber: i + 1, Text: line))
                .Where(t => t.Text.Contains("Random.Shared.", StringComparison.Ordinal)
                         || t.Text.Contains("new Random(",   StringComparison.Ordinal)))
            .ToArray();

        offending.Should().BeEmpty(
            DeterministicBgmPicker.Reason(
                $"random-residue|count={offending.Length}|first={(offending.Length > 0 ? offending[0].File + ':' + offending[0].LineNumber : "n/a")}"));
    }

    private static string ResolveRepoFolder(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }
        return relative;
    }
}
