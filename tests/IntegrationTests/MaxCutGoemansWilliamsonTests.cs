using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class MaxCutGoemansWilliamsonTests
{
    [Fact]
    public void Solve_K4Complete_CutAtLeastHalf()
    {
        // Complete K4: all weights 1, total weight = 6, optimal cut = 4 (bipartition 2/2 cuts 4 edges).
        var w = new double[4, 4];
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
                if (i != j) w[i, j] = 1.0;
        var r = MaxCutGoemansWilliamson.Solve(w);
        Assert.True(r.CutValue >= 3.0); // >= W/2 = 3
        Assert.True(r.CutValue <= 4.0 + 1e-9);
    }

    [Fact]
    public void Solve_CycleC4_FindsOptimalCut()
    {
        // 4-cycle 0-1-2-3-0: optimal bipartition cuts all 4 edges.
        var w = new double[4, 4];
        w[0, 1] = w[1, 0] = 1;
        w[1, 2] = w[2, 1] = 1;
        w[2, 3] = w[3, 2] = 1;
        w[3, 0] = w[0, 3] = 1;
        var r = MaxCutGoemansWilliamson.Solve(w);
        Assert.Equal(4.0, r.CutValue, 9);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => MaxCutGoemansWilliamson.Solve(null!));
        Assert.Throws<ArgumentException>(() => MaxCutGoemansWilliamson.Solve(new double[0, 0]));
        Assert.Throws<ArgumentException>(() => MaxCutGoemansWilliamson.Solve(new double[2, 3]));
        var bad = new double[2, 2]; bad[0, 1] = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => MaxCutGoemansWilliamson.Solve(bad));
    }
}
