using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class QrHouseholderProjectorTests
{
    private static double[][] MatMul(double[][] A, double[][] B)
    {
        int m = A.Length, k = A[0].Length, n = B[0].Length;
        var C = new double[m][];
        for (int i = 0; i < m; i++) { C[i] = new double[n]; for (int j = 0; j < n; j++) { double s = 0; for (int t = 0; t < k; t++) s += A[i][t] * B[t][j]; C[i][j] = s; } }
        return C;
    }

    [Fact]
    public void Run_SquareMatrix_Reconstructs()
    {
        var A = new double[][]
        {
            new[] { 12.0, -51.0, 4.0 },
            new[] { 6.0, 167.0, -68.0 },
            new[] { -4.0, 24.0, -41.0 }
        };
        var r = QrHouseholderProjector.Run(A);
        var Q = new double[3][]; for (int i = 0; i < 3; i++) Q[i] = (double[])r.Q[i].Clone();
        var R = new double[3][]; for (int i = 0; i < 3; i++) R[i] = (double[])r.R[i].Clone();
        var QR = MatMul(Q, R);
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                Assert.Equal(A[i][j], QR[i][j], 6);
        // R upper triangular
        for (int i = 1; i < 3; i++)
            for (int j = 0; j < i; j++)
                Assert.Equal(0, R[i][j], 6);
    }

    [Fact]
    public void Run_QIsOrthogonal()
    {
        var A = new double[][]
        {
            new[] { 1.0, 2.0 },
            new[] { 3.0, 4.0 },
            new[] { 5.0, 6.0 }
        };
        var r = QrHouseholderProjector.Run(A);
        // Q^T Q = I
        int m = r.Rows;
        for (int i = 0; i < m; i++)
            for (int j = 0; j < m; j++)
            {
                double s = 0;
                for (int k = 0; k < m; k++) s += r.Q[k][i] * r.Q[k][j];
                Assert.Equal(i == j ? 1.0 : 0.0, s, 6);
            }
    }

    [Fact]
    public void Run_TallMatrix_Reconstructs()
    {
        var A = new double[][]
        {
            new[] { 1.0, 0.0 },
            new[] { 1.0, 1.0 },
            new[] { 0.0, 1.0 },
            new[] { 1.0, 1.0 }
        };
        var r = QrHouseholderProjector.Run(A);
        var Q = new double[4][]; for (int i = 0; i < 4; i++) Q[i] = (double[])r.Q[i].Clone();
        var R = new double[4][]; for (int i = 0; i < 4; i++) R[i] = (double[])r.R[i].Clone();
        var QR = MatMul(Q, R);
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 2; j++)
                Assert.Equal(A[i][j], QR[i][j], 6);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => QrHouseholderProjector.Run(Array.Empty<double[]>()));
        Assert.Throws<ArgumentException>(() => QrHouseholderProjector.Run(new[] { new[] { 1.0, 2.0 }, new[] { 3.0, 4.0, 5.0 } }));
        // m < n
        Assert.Throws<ArgumentException>(() => QrHouseholderProjector.Run(new[] { new[] { 1.0, 2.0, 3.0 } }));
    }
}
