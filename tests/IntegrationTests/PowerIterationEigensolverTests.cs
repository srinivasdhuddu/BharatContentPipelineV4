using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PowerIterationEigensolverTests
{
    [Fact]
    public void Run_FindsDominantEigenvalueOfDiagonal()
    {
        var A = new double[][]
        {
            new[] { 5.0, 0.0, 0.0 },
            new[] { 0.0, 2.0, 0.0 },
            new[] { 0.0, 0.0, 1.0 }
        };
        var r = PowerIterationEigensolver.Run(A);
        Assert.True(r.Converged);
        Assert.Equal(5.0, r.Eigenvalue, 6);
        Assert.True(Math.Abs(r.Eigenvector[0]) > 0.99);
    }

    [Fact]
    public void Run_SymmetricMatrix_RayleighMatches()
    {
        // A = [[2, 1],[1, 2]]; eigenvalues 3 and 1.
        var A = new double[][] { new[] { 2.0, 1.0 }, new[] { 1.0, 2.0 } };
        var r = PowerIterationEigensolver.Run(A);
        Assert.True(r.Converged);
        Assert.Equal(3.0, r.Eigenvalue, 6);
        // Eigenvector should be (1,1)/sqrt(2) up to sign.
        double a = Math.Abs(r.Eigenvector[0]);
        double b = Math.Abs(r.Eigenvector[1]);
        Assert.Equal(a, b, 6);
    }

    [Fact]
    public void Run_CustomInitial_NormalisedFirst()
    {
        var A = new double[][] { new[] { 4.0, 0.0 }, new[] { 0.0, 1.0 } };
        var r = PowerIterationEigensolver.Run(A, initial: new[] { 10.0, 0.0 });
        Assert.True(r.Converged);
        Assert.Equal(4.0, r.Eigenvalue, 6);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => PowerIterationEigensolver.Run(Array.Empty<double[]>()));
        Assert.Throws<ArgumentException>(() => PowerIterationEigensolver.Run(new[] { new[] { 1.0, 2.0 } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => PowerIterationEigensolver.Run(new[] { new[] { 1.0 } }, maxIterations: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PowerIterationEigensolver.Run(new[] { new[] { 1.0 } }, tolerance: 0));
        Assert.Throws<ArgumentException>(() => PowerIterationEigensolver.Run(new[] { new[] { 1.0 } }, initial: new[] { 0.0 }));
        Assert.Throws<ArgumentException>(() => PowerIterationEigensolver.Run(new[] { new[] { 1.0 } }, initial: new[] { 1.0, 2.0 }));
    }
}
