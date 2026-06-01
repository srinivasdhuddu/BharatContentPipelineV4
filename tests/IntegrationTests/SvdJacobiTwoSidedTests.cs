using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class SvdJacobiTwoSidedTests
{
    [Fact]
    public void Diagonal_SingularValues_RecoveredSorted()
    {
        var A = new double[,] { { 3, 0 }, { 0, 5 } };
        var r = SvdJacobiTwoSided.Decompose(A);
        Assert.Equal(5.0, r.Singular[0], 6);
        Assert.Equal(3.0, r.Singular[1], 6);
    }

    [Fact]
    public void SquareSumOfSingulars_EqualsFrobeniusSquared()
    {
        var A = new double[,] { { 1, 2 }, { 3, 4 } };
        double frob = 0;
        for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) frob += A[i, j] * A[i, j];
        var r = SvdJacobiTwoSided.Decompose(A);
        double sum = 0;
        foreach (var s in r.Singular) sum += s * s;
        Assert.Equal(frob, sum, 6);
    }
}
