using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class AlternatingDirectionMethodMultipliersTests
{
    [Fact]
    public void SolveLasso_ZeroLambda_RecoversLeastSquares()
    {
        // A = I (3x3), b = [1,2,3]. Lasso with lambda=0 -> x = b.
        var A = new double[3, 3]; for (int i = 0; i < 3; i++) A[i, i] = 1;
        var b = new double[] { 1, 2, 3 };
        var r = AlternatingDirectionMethodMultipliers.SolveLasso(A, b, 0.0, rho: 1.0, maxIter: 200);
        Assert.Equal(1.0, r.Z[0], 4);
        Assert.Equal(2.0, r.Z[1], 4);
        Assert.Equal(3.0, r.Z[2], 4);
    }

    [Fact]
    public void SolveLasso_LargeLambda_ZeroSolution()
    {
        var A = new double[2, 2]; for (int i = 0; i < 2; i++) A[i, i] = 1;
        var b = new double[] { 1, 2 };
        var r = AlternatingDirectionMethodMultipliers.SolveLasso(A, b, 100.0, rho: 1.0, maxIter: 200);
        // Soft-threshold zero out everything.
        Assert.Equal(0.0, r.Z[0], 4);
        Assert.Equal(0.0, r.Z[1], 4);
    }

    [Fact]
    public void SolveLasso_ResidualsConverge()
    {
        var A = new double[3, 2] { { 1, 0 }, { 0, 1 }, { 1, 1 } };
        var b = new double[] { 1, 1, 2 };
        var r = AlternatingDirectionMethodMultipliers.SolveLasso(A, b, 0.1, rho: 1.0, maxIter: 500, tol: 1e-6);
        Assert.True(r.PrimalResidual < 1e-3);
        Assert.True(r.DualResidual < 1e-3);
    }

    [Fact]
    public void SolveLasso_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => AlternatingDirectionMethodMultipliers.SolveLasso(null!, new double[1], 0.1));
        Assert.Throws<ArgumentNullException>(() => AlternatingDirectionMethodMultipliers.SolveLasso(new double[1, 1], null!, 0.1));
        Assert.Throws<ArgumentException>(() => AlternatingDirectionMethodMultipliers.SolveLasso(new double[1, 1], new double[2], 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AlternatingDirectionMethodMultipliers.SolveLasso(new double[1, 1], new double[1], -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AlternatingDirectionMethodMultipliers.SolveLasso(new double[1, 1], new double[1], 0.1, rho: 0));
    }
}
