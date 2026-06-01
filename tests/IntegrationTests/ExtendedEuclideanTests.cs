using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ExtendedEuclideanTests
{
    [Theory]
    [InlineData(240L, 46L, 2L)]
    [InlineData(252L, 105L, 21L)]
    [InlineData(17L, 13L, 1L)]
    [InlineData(0L, 7L, 7L)]
    [InlineData(7L, 0L, 7L)]
    [InlineData(-30L, 12L, 6L)]
    public void Compute_Bezout_Identity_Holds(long a, long b, long expectedGcd)
    {
        var r = ExtendedEuclidean.Compute(a, b);
        Assert.Equal(expectedGcd, r.Gcd);
        Assert.Equal(r.Gcd, a * r.X + b * r.Y);
    }

    [Theory]
    [InlineData(3L, 11L, 4L)]    // 3*4 = 12 ≡ 1 (mod 11)
    [InlineData(7L, 26L, 15L)]   // 7*15 = 105 = 4*26 + 1
    [InlineData(1L, 5L, 1L)]
    public void ModularInverse_Existing(long a, long m, long expected)
    {
        var r = ExtendedEuclidean.ModularInverse(a, m);
        Assert.True(r.Exists);
        Assert.Equal(expected, r.Inverse);
        Assert.Equal(1L, ((a % m) * r.Inverse) % m);
    }

    [Fact]
    public void ModularInverse_NotCoprime_ReturnsExistsFalse()
    {
        var r = ExtendedEuclidean.ModularInverse(6, 9);
        Assert.False(r.Exists);
    }

    [Fact]
    public void ModularInverse_Validates_Modulus()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ExtendedEuclidean.ModularInverse(3, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExtendedEuclidean.ModularInverse(3, -5));
    }
}
