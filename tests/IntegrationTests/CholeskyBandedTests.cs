using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class CholeskyBandedTests
{
    [Fact]
    public void Reconstructs_LLT_EqualsA()
    {
        // SPD tridiagonal.
        var A = new double[,] { { 4, 1, 0 }, { 1, 3, 1 }, { 0, 1, 2 } };
        var r = CholeskyBanded.Decompose(A, halfBandwidth: 1);
        for (int i = 0; i < 3; i++)
            for (int j = 0; j <= i; j++)
            {
                double s = 0;
                for (int k = 0; k <= j; k++) s += r.L[i, k] * r.L[j, k];
                Assert.Equal(A[i, j], s, 6);
            }
    }

    [Fact]
    public void NonSpd_Throws()
    {
        var A = new double[,] { { 1, 2 }, { 2, 1 } };
        Assert.Throws<InvalidOperationException>(() => CholeskyBanded.Decompose(A, 1));
    }

    [Fact]
    public void Validates_Input()
    {
        var A = new double[,] { { 1, 0 }, { 0, 1 } };
        Assert.Throws<ArgumentOutOfRangeException>(() => CholeskyBanded.Decompose(A, -1));
    }
}
