using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BudgetForecasterTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => BudgetForecaster.Forecast(null!, 1));

    [Fact]
    public void Bad_horizon_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => BudgetForecaster.Forecast(new long[] { 1, 2 }, 0));

    [Fact]
    public void Negative_sample_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => BudgetForecaster.Forecast(new long[] { 1, -1 }, 1));

    [Fact]
    public void Too_few_samples_invalid()
    {
        var r = BudgetForecaster.Forecast(new long[] { 100 }, horizonDays: 3);
        Assert.False(r.IsForecastValid);
        Assert.Equal(0, r.ProjectedHorizonSpendMs);
    }

    [Fact]
    public void Linear_growth_extrapolates()
    {
        // y = 100 + 10*x for x = 0..4 -> {100,110,120,130,140}
        // horizon=3 days projects x=5,6,7 -> 150+160+170 = 480
        var r = BudgetForecaster.Forecast(new long[] { 100, 110, 120, 130, 140 }, horizonDays: 3);
        Assert.True(r.IsForecastValid);
        Assert.Equal(10.0, r.Slope, 6);
        Assert.Equal(100.0, r.Intercept, 6);
        Assert.Equal(480, r.ProjectedHorizonSpendMs);
    }

    [Fact]
    public void Budget_at_risk_flag()
    {
        var r = BudgetForecaster.Forecast(new long[] { 100, 110, 120, 130, 140 }, horizonDays: 3, budgetMs: 100);
        Assert.True(r.BudgetAtRisk);
    }

    [Fact]
    public void Budget_safe_flag()
    {
        var r = BudgetForecaster.Forecast(new long[] { 100, 110, 120, 130, 140 }, horizonDays: 3, budgetMs: 10_000);
        Assert.False(r.BudgetAtRisk);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = BudgetForecaster.Forecast(new long[] { 1, 2, 3 }, 1);
        Assert.Contains("VL.cog.budget-forecast", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new long[] { 100, 200, 300, 400 };
        var a = BudgetForecaster.Forecast(input, 5);
        var b = BudgetForecaster.Forecast(input, 5);
        Assert.Equal(a.ProjectedHorizonSpendMs, b.ProjectedHorizonSpendMs);
    }
}
