using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class LaplacianMatrixBuilderTests
{
    [Fact]
    public void Build_K3_Laplacian_RowSumsZero()
    {
        // K3: all weights 1.
        var w = new double[3, 3];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                if (i != j) w[i, j] = 1;
        var r = LaplacianMatrixBuilder.Build(w);
        // L = D - W; degrees all 2.
        for (int i = 0; i < 3; i++) Assert.Equal(2.0, r.Degrees[i]);
        // Row sums of L are 0.
        for (int i = 0; i < 3; i++)
        {
            double s = 0;
            for (int j = 0; j < 3; j++) s += r.Combinatorial[i, j];
            Assert.Equal(0.0, s, 9);
        }
        // L_sym diagonal = 1; off-diag = -1/2.
        Assert.Equal(1.0, r.Normalised[0, 0], 9);
        Assert.Equal(-0.5, r.Normalised[0, 1], 9);
    }

    [Fact]
    public void Build_PathGraph_DegreesCorrect()
    {
        // 4-node path 0-1-2-3.
        var w = new double[4, 4];
        w[0, 1] = w[1, 0] = 1;
        w[1, 2] = w[2, 1] = 1;
        w[2, 3] = w[3, 2] = 1;
        var r = LaplacianMatrixBuilder.Build(w);
        Assert.Equal(1.0, r.Degrees[0]);
        Assert.Equal(2.0, r.Degrees[1]);
        Assert.Equal(2.0, r.Degrees[2]);
        Assert.Equal(1.0, r.Degrees[3]);
    }

    [Fact]
    public void Build_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => LaplacianMatrixBuilder.Build(null!));
        Assert.Throws<ArgumentException>(() => LaplacianMatrixBuilder.Build(new double[0, 0]));
        Assert.Throws<ArgumentException>(() => LaplacianMatrixBuilder.Build(new double[2, 3]));
        var bad = new double[2, 2]; bad[0, 1] = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => LaplacianMatrixBuilder.Build(bad));
        var asym = new double[2, 2]; asym[0, 1] = 1; asym[1, 0] = 2;
        Assert.Throws<ArgumentException>(() => LaplacianMatrixBuilder.Build(asym));
    }
}
