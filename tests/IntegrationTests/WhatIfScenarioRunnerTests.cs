using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class WhatIfScenarioRunnerTests
{
    [Fact]
    public void Run_NullScenarios_Throws() =>
        Assert.Throws<ArgumentNullException>(() => WhatIfScenarioRunner.Run(100, null!));

    [Fact]
    public void Scenario_DeltaBelowMinusOne_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new WhatIfScenario("x", -1.5));

    [Fact]
    public void Run_Empty_BaselineEverywhere()
    {
        var report = WhatIfScenarioRunner.Run(100, Array.Empty<WhatIfScenario>());
        Assert.Empty(report.Rows);
        Assert.Equal(100, report.BestValue);
        Assert.Equal(100, report.WorstValue);
        Assert.Contains("VL.cog.whatif", report.Reason);
    }

    [Fact]
    public void Run_AppliesDelta()
    {
        var report = WhatIfScenarioRunner.Run(100, new[] { new WhatIfScenario("up", 0.2) });
        Assert.Equal(120, report.Rows[0].ProjectedValue, 5);
        Assert.Equal(20, report.Rows[0].AbsoluteChange, 5);
    }

    [Fact]
    public void Run_RanksByAbsoluteChangeDesc()
    {
        var scenarios = new[]
        {
            new WhatIfScenario("small", 0.1),
            new WhatIfScenario("big", 0.5),
        };
        var report = WhatIfScenarioRunner.Run(100, scenarios);
        Assert.Equal("big", report.Rows[0].Name);
        Assert.Equal(1, report.Rows[0].Rank);
    }

    [Fact]
    public void Run_BestAndWorst_Identified()
    {
        var scenarios = new[]
        {
            new WhatIfScenario("up", 0.5),
            new WhatIfScenario("down", -0.3),
            new WhatIfScenario("flat", 0.0),
        };
        var report = WhatIfScenarioRunner.Run(100, scenarios);
        Assert.Equal("up", report.BestScenario);
        Assert.Equal("down", report.WorstScenario);
    }

    [Fact]
    public void Run_NegativeDelta_Reduces()
    {
        var report = WhatIfScenarioRunner.Run(100, new[] { new WhatIfScenario("d", -0.25) });
        Assert.Equal(75, report.Rows[0].ProjectedValue, 5);
    }

    [Fact]
    public void Run_Deterministic()
    {
        var s = new[] { new WhatIfScenario("a", 0.1), new WhatIfScenario("b", 0.2) };
        var x = WhatIfScenarioRunner.Run(100, s);
        var y = WhatIfScenarioRunner.Run(100, s);
        Assert.Equal(x.Rows.Select(r => r.Name), y.Rows.Select(r => r.Name));
    }

    [Fact]
    public void Run_ZeroBaseline_AllZero()
    {
        var report = WhatIfScenarioRunner.Run(0, new[] { new WhatIfScenario("x", 0.5) });
        Assert.Equal(0, report.Rows[0].ProjectedValue);
    }
}
