using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SvdJacobiProjectorTests
{
    [Fact]
    public void Run_DiagonalMatrix_RecoversSingularValues()
    {
        var A = new double[][]
        {
            new[] { 3.0, 0.0, 0.0 },
            new[] { 0.0, 5.0, 0.0 },
            new[] { 0.0, 0.0, 1.0 }
        };
        var r = SvdJacobiProjector.Run(A);
        var sigmas = r.Singular.OrderByDescending(x => x).ToArray();
        Assert.Equal(5.0, sigmas[0], 6);
        Assert.Equal(3.0, sigmas[1], 6);
        Assert.Equal(1.0, sigmas[2], 6);
    }

    [Fact]
    public void Run_Reconstructs_AEqualsUSigmaVt()
    {
        var A = new double[][]
        {
            new[] { 1.0, 2.0 },
            new[] { 3.0, 4.0 },
            new[] { 5.0, 6.0 }
        };
        var r = SvdJacobiProjector.Run(A);
        // Reconstruct: A_ij = sum_k U[i,k] * sigma[k] * V[j,k]
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 2; j++)
            {
                double s = 0;
                for (int k = 0; k < 2; k++) s += r.U[i][k] * r.Singular[k] * r.V[j][k];
                Assert.Equal(A[i][j], s, 6);
            }
    }

    [Fact]
    public void Run_VIsOrthogonal()
    {
        var A = new double[][]
        {
            new[] { 1.0, 0.5 },
            new[] { 0.5, 1.0 },
            new[] { 0.2, 0.3 }
        };
        var r = SvdJacobiProjector.Run(A);
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
            {
                double s = 0;
                for (int k = 0; k < 2; k++) s += r.V[k][i] * r.V[k][j];
                Assert.Equal(i == j ? 1.0 : 0.0, s, 6);
            }
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => SvdJacobiProjector.Run(Array.Empty<double[]>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => SvdJacobiProjector.Run(new[] { new[] { 1.0 } }, tolerance: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SvdJacobiProjector.Run(new[] { new[] { 1.0 } }, maxSweeps: 0));
        Assert.Throws<ArgumentException>(() => SvdJacobiProjector.Run(new[] { new[] { 1.0, 2.0, 3.0 } }));
    }
}
