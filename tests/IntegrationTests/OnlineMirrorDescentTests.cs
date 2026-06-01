using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class OnlineMirrorDescentTests
{
    [Fact]
    public void Play_ConcentratesOnBestCoordinate()
    {
        int T = 200, K = 4;
        var grads = new double[T][];
        for (int t = 0; t < T; t++) grads[t] = new[] { -1.0, 0.0, 0.0, 0.0 };
        var r = OnlineMirrorDescent.Play(grads, 0.1);
        // Iterates should concentrate mass on coordinate 0.
        Assert.True(r.Iterates[T][0] > 0.99);
        // Each iterate is a probability vector.
        for (int t = 0; t <= T; t++)
        {
            double s = 0; for (int i = 0; i < K; i++) s += r.Iterates[t][i];
            Assert.Equal(1.0, s, 9);
        }
    }

    [Fact]
    public void Play_ConstantGradient_LossLinearInT()
    {
        int T = 10;
        var grads = new double[T][];
        for (int t = 0; t < T; t++) grads[t] = new[] { 0.5, 0.5 };
        var r = OnlineMirrorDescent.Play(grads, 0.01);
        // <g,x>=0.5 for any simplex point.
        Assert.Equal(5.0, r.TotalLoss, 9);
    }

    [Fact]
    public void Play_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => OnlineMirrorDescent.Play(null!, 0.1));
        Assert.Throws<ArgumentException>(() => OnlineMirrorDescent.Play(Array.Empty<double[]>(), 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OnlineMirrorDescent.Play(new[] { new[] { 0.0 } }, 0));
    }
}
