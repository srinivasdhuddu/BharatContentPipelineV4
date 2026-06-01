using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class HazanLogarithmicRegretTests
{
    [Fact]
    public void Play_QuadraticOracle_LossDecreases()
    {
        // 1D quadratic f(x) = (x - 3)^2; gradient = 2*(x - 3). Initial loss = 9.
        var x0 = new[] { 0.0 };
        int T = 500;
        var r = HazanLogarithmicRegret.Play(x0,
            x => { double d = x[0] - 3.0; return (d * d, new[] { 2 * d }); },
            rounds: T, alpha: 2.0);
        // ONS produces sublinear regret; late iterate should be closer to optimum.
        double late = 0; int last = 50;
        for (int t = T - last; t < T; t++) late += r.Losses[t];
        late /= last;
        Assert.True(late < 9.0, $"late avg loss {late} should improve over initial 9.0");
        // Iterate should have moved positive direction (toward 3).
        Assert.True(r.Iterates[T][0] > 0);
    }

    [Fact]
    public void Play_SingleRound_RecordsOneLoss()
    {
        var r = HazanLogarithmicRegret.Play(new[] { 0.5 },
            x => (x[0] * x[0], new[] { 2 * x[0] }),
            rounds: 1, alpha: 1.0);
        Assert.Single(r.Losses);
        Assert.Equal(0.25, r.Losses[0], 9);
    }

    [Fact]
    public void Play_Validates_Inputs()
    {
        Func<double[], (double, double[])> oracle = x => (0, new double[1]);
        Assert.Throws<ArgumentNullException>(() => HazanLogarithmicRegret.Play(null!, oracle, 1, 1));
        Assert.Throws<ArgumentNullException>(() => HazanLogarithmicRegret.Play(new[] { 0.0 }, null!, 1, 1));
        Assert.Throws<ArgumentException>(() => HazanLogarithmicRegret.Play(Array.Empty<double>(), oracle, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HazanLogarithmicRegret.Play(new[] { 0.0 }, oracle, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HazanLogarithmicRegret.Play(new[] { 0.0 }, oracle, 1, 0));
    }
}
