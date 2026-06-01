using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class RandomizedResponseTests
{
    [Fact]
    public void Run_DebiasedFraction_RecoversTrueProportion()
    {
        // 70% ones in a sample of 5000.
        var truth = new int[5000];
        for (int i = 0; i < truth.Length; i++) truth[i] = i < 3500 ? 1 : 0;
        var r = RandomizedResponse.Run(truth, epsilon: 1.5, seed: 7);
        Assert.InRange(r.DebiasedFraction, 0.65, 0.75);
    }

    [Fact]
    public void Run_LengthMatches()
    {
        var truth = new int[] { 0, 1, 0, 1, 1, 0 };
        var r = RandomizedResponse.Run(truth, epsilon: 1.0, seed: 1);
        Assert.Equal(truth.Length, r.Responses.Length);
    }

    [Fact]
    public void Run_DeterministicGivenSeed()
    {
        var truth = new int[] { 1, 0, 1, 0, 1 };
        var a = RandomizedResponse.Run(truth, 0.5, seed: 42);
        var b = RandomizedResponse.Run(truth, 0.5, seed: 42);
        Assert.Equal(a.Responses, b.Responses);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => RandomizedResponse.Run(null!, 1.0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RandomizedResponse.Run(new int[] { 0 }, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RandomizedResponse.Run(new int[] { 2 }, 1.0, 0));
    }
}
