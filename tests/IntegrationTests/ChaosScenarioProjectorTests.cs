using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ChaosScenarioProjectorTests
{
    [Fact]
    public void Null_scenarios_throws()
        => Assert.Throws<ArgumentNullException>(() => ChaosScenarioProjector.Project(100, null!));

    [Fact]
    public void Negative_baseline_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => ChaosScenarioProjector.Project(-1, Array.Empty<ChaosScenario>()));

    [Fact]
    public void Bad_probability_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new ChaosScenario("x", 1.5, 0.5));

    [Fact]
    public void Bad_multiplier_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new ChaosScenario("x", 0.5, 1.5));

    [Fact]
    public void Empty_scenarios_baseline_unchanged()
    {
        var r = ChaosScenarioProjector.Project(100, Array.Empty<ChaosScenario>());
        Assert.Empty(r.Projections);
        Assert.Equal(100, r.WorstExpectedThroughput);
    }

    [Fact]
    public void Math_matches_formula()
    {
        // baseline=100, p=0.5, multiplier=0.0 -> expected = 100 * (0.5*0 + 0.5) = 50.
        var r = ChaosScenarioProjector.Project(100, new[]
        {
            new ChaosScenario("half-fail", 0.5, 0.0),
        });
        Assert.Equal(50.0, r.Projections[0].ExpectedThroughput, 6);
    }

    [Fact]
    public void Worst_scenario_has_lowest_throughput()
    {
        var r = ChaosScenarioProjector.Project(100, new[]
        {
            new ChaosScenario("mild",  0.1, 0.5),
            new ChaosScenario("severe", 1.0, 0.0),
            new ChaosScenario("none",   0.0, 0.0),
        });
        Assert.Equal("severe", r.WorstScenario);
        Assert.Equal(0.0, r.WorstExpectedThroughput, 6);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = ChaosScenarioProjector.Project(1, Array.Empty<ChaosScenario>());
        Assert.Contains("VL.cog.chaos", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { new ChaosScenario("a", 0.5, 0.5), new ChaosScenario("b", 0.2, 0.8) };
        var a = ChaosScenarioProjector.Project(100, input);
        var b = ChaosScenarioProjector.Project(100, input);
        Assert.Equal(a.WorstScenario, b.WorstScenario);
    }
}
