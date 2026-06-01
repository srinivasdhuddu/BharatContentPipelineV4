using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class QrHouseholderDecompTests
{
    [Fact]
    public void QR_Reconstructs_A()
    {
        var A = new double[,] { { 12, -51, 4 }, { 6, 167, -68 }, { -4, 24, -41 } };
        var r = QrHouseholderDecomp.Decompose(A);
        // A ?= Q R
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                double s = 0;
                for (int k = 0; k < 3; k++) s += r.Q[i, k] * r.R[k, j];
                Assert.Equal(A[i, j], s, 6);
            }
    }

    [Fact]
    public void R_IsUpperTriangular()
    {
        var A = new double[,] { { 1, 2 }, { 3, 4 }, { 5, 6 } };
        var r = QrHouseholderDecomp.Decompose(A);
        for (int i = 1; i < 3; i++) for (int j = 0; j < i && j < 2; j++) Assert.True(Math.Abs(r.R[i, j]) < 1e-9);
    }

    [Fact]
    public void Q_IsOrthogonal()
    {
        var A = new double[,] { { 1, 1 }, { 0, 1 }, { 1, 0 } };
        var r = QrHouseholderDecomp.Decompose(A);
        // Q^T Q = I
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                double s = 0;
                for (int k = 0; k < 3; k++) s += r.Q[k, i] * r.Q[k, j];
                Assert.Equal(i == j ? 1.0 : 0.0, s, 6);
            }
    }
}
