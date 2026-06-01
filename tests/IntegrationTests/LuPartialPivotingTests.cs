using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class LuPartialPivotingTests
{
    [Fact]
    public void Reconstructs_PA_EqualsLU()
    {
        var A = new double[,] { { 2, 1, 1 }, { 4, -6, 0 }, { -2, 7, 2 } };
        var r = LuPartialPivoting.Decompose(A);
        // P A == L U  ; check by reconstructing PA from r.Pivot
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                double lu = 0;
                for (int k = 0; k < 3; k++) lu += r.L[i, k] * r.U[k, j];
                Assert.Equal(A[r.Pivot[i], j], lu, 6);
            }
    }

    [Fact]
    public void Determinant_Via_LU_MatchesExpected()
    {
        var A = new double[,] { { 1, 2 }, { 3, 4 } }; // det = -2
        var r = LuPartialPivoting.Decompose(A);
        double det = r.Sign;
        for (int i = 0; i < 2; i++) det *= r.U[i, i];
        Assert.Equal(-2.0, det, 6);
    }

    [Fact]
    public void Singular_Throws()
    {
        var A = new double[,] { { 1, 2 }, { 2, 4 } };
        Assert.Throws<InvalidOperationException>(() => LuPartialPivoting.Decompose(A));
    }
}
