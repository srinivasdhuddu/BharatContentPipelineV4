using System;
using System.Collections.Generic;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ChineseRemainderTheoremTests
{
    [Fact]
    public void CoprimeModuli_ClassicSunzi()
    {
        // x ≡ 2 (mod 3), x ≡ 3 (mod 5), x ≡ 2 (mod 7) -> x = 23 (mod 105)
        var r = ChineseRemainderTheorem.Solve(
            new BigInteger[] { 2, 3, 2 },
            new BigInteger[] { 3, 5, 7 });
        Assert.True(r.Exists);
        Assert.Equal((BigInteger)23, r.Solution);
        Assert.Equal((BigInteger)105, r.Modulus);
    }

    [Fact]
    public void NonCoprime_Consistent_Merges()
    {
        // x ≡ 2 (mod 6), x ≡ 8 (mod 9) -> compatible since (8-2)=6 divisible by gcd(6,9)=3.
        // lcm(6,9) = 18; checking: x=8 satisfies both (8 mod 6 = 2; 8 mod 9 = 8). So x = 8 (mod 18).
        var r = ChineseRemainderTheorem.Solve(
            new BigInteger[] { 2, 8 },
            new BigInteger[] { 6, 9 });
        Assert.True(r.Exists);
        Assert.Equal((BigInteger)8, r.Solution);
        Assert.Equal((BigInteger)18, r.Modulus);
    }

    [Fact]
    public void NonCoprime_Inconsistent_ReturnsExistsFalse()
    {
        // x ≡ 1 (mod 4), x ≡ 2 (mod 6) -> gcd=2, diff=1, not divisible.
        var r = ChineseRemainderTheorem.Solve(
            new BigInteger[] { 1, 2 },
            new BigInteger[] { 4, 6 });
        Assert.False(r.Exists);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ChineseRemainderTheorem.Solve(null!, new BigInteger[] { 3 }));
        Assert.Throws<ArgumentNullException>(() =>
            ChineseRemainderTheorem.Solve(new BigInteger[] { 1 }, null!));
        Assert.Throws<ArgumentException>(() =>
            ChineseRemainderTheorem.Solve(new BigInteger[] { 1 }, new BigInteger[] { 3, 5 }));
        Assert.Throws<ArgumentException>(() =>
            ChineseRemainderTheorem.Solve(Array.Empty<BigInteger>(), Array.Empty<BigInteger>()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ChineseRemainderTheorem.Solve(new BigInteger[] { 0 }, new BigInteger[] { 0 }));
    }
}
