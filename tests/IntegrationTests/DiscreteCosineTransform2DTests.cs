using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class DiscreteCosineTransform2DTests
{
    [Fact]
    public void Forward_Inverse_RoundTrip()
    {
        // 4x4 ramp.
        var x = new double[4, 4];
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++) x[i, j] = i * 4 + j;
        var Y = DiscreteCosineTransform2D.Forward(x).Coefficients;
        var X = DiscreteCosineTransform2D.Inverse(Y).Coefficients;
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
                Assert.Equal(x[i, j], X[i, j], 9);
    }

    [Fact]
    public void Forward_Constant_OnlyDcCoefficient()
    {
        // Constant input -> only DC coefficient non-zero.
        int N = 4, M = 4;
        var x = new double[N, M];
        for (int i = 0; i < N; i++) for (int j = 0; j < M; j++) x[i, j] = 7.0;
        var r = DiscreteCosineTransform2D.Forward(x);
        // DC = sqrt(1/N)*sqrt(1/M) * sum = sqrt(1/16) * 16 * 7 = 0.25 * 112 = 28.
        Assert.Equal(28.0, r.Coefficients[0, 0], 9);
        for (int u = 0; u < N; u++)
            for (int v = 0; v < M; v++)
                if (u != 0 || v != 0)
                    Assert.True(Math.Abs(r.Coefficients[u, v]) < 1e-9);
    }

    [Fact]
    public void Forward_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => DiscreteCosineTransform2D.Forward(null!));
        Assert.Throws<ArgumentException>(() => DiscreteCosineTransform2D.Forward(new double[0, 0]));
    }
}
