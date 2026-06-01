using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class DeutschJozsaOracleTests
{
    [Fact]
    public void ConstantZero_DetectedAsConstant()
    {
        var f = new int[8]; // all zeros
        var r = DeutschJozsaOracle.Run(f, 3);
        Assert.True(r.IsConstant);
        Assert.Equal(1.0, r.ZeroStringProbability, 9);
    }

    [Fact]
    public void ConstantOne_DetectedAsConstant()
    {
        var f = new int[8];
        for (int i = 0; i < 8; i++) f[i] = 1;
        var r = DeutschJozsaOracle.Run(f, 3);
        Assert.True(r.IsConstant);
    }

    [Fact]
    public void Balanced_DetectedAsBalanced()
    {
        var f = new int[8];
        for (int i = 0; i < 8; i++) f[i] = i & 1; // half zeros half ones
        var r = DeutschJozsaOracle.Run(f, 3);
        Assert.False(r.IsConstant);
        Assert.True(r.ZeroStringProbability < 1e-9);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentException>(() => DeutschJozsaOracle.Run(new int[3], 2));
    }
}
