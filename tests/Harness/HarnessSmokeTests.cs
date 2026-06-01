using System;
using System.Linq;
using System.Threading.Tasks;
using BharatHarness.Cost;
using BharatHarness.Determinism;
using BharatHarness.Fixtures;
using BharatHarness.Scenarios;
using FluentAssertions;
using Xunit;

namespace BharatHarness;

/// <summary>
/// HARNESS.11 — live smoke for the harness itself.  Boots the Testcontainers fixture once,
/// runs the 5 baseline scenarios in registry order, asserts every scenario reports
/// success and the cumulative wall-clock budget &lt; 90 s.
///
/// Gated on <c>RUN_HARNESS_SMOKE=1</c> — by default these tests are no-ops so the fast
/// architectural CI loop (`tests/IntegrationTests`) doesn't pay the Testcontainers boot.
/// </summary>
[Collection(nameof(HarnessCollection))]
public sealed class HarnessSmokeTests
{
    private readonly HarnessFixture _fixture;

    public HarnessSmokeTests(HarnessFixture fixture) => _fixture = fixture;

    private static bool LiveMode =>
        string.Equals(Environment.GetEnvironmentVariable("RUN_HARNESS_SMOKE"), "1", StringComparison.Ordinal);

    [Fact]
    public void Registry_HasAllFiveBaselineScenarios()
    {
        // PERF.1 grew the roster to six (S06_Perf).  S01–S05 remain the baseline must-haves.
        ScenarioRegistry.Ids.Should().Contain(new[] { "S01", "S02", "S03", "S04", "S05" });
        ScenarioRegistry.All.Should().HaveCountGreaterThanOrEqualTo(5);
    }

    [Fact]
    public async Task AllScenarios_Succeed_WithinBudget()
    {
        if (!LiveMode) return; // baseline pass — engages with `RUN_HARNESS_SMOKE=1` + Docker.

        var totalSw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var scenario in ScenarioRegistry.All)
        {
            var ctx = new ScenarioContext(
                Fixture: _fixture,
                Clock: FrozenClock.Default,
                Random: DeterministicRandom.FromString(scenario.Id),
                Cost: new CostLedger(),
                ArtefactRoot: System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"harness_{scenario.Id}"));

            var result = await scenario.RunAsync(ctx, default);
            result.Success.Should().BeTrue($"scenario {scenario.Id} ({scenario.Description}) failed: {result.FailureReason}");
        }
        totalSw.Stop();
        totalSw.Elapsed.TotalSeconds.Should().BeLessThan(90, "5-scenario run must fit in the 90-s budget.");
    }
}
