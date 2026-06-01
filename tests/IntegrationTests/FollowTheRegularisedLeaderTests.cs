using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class FollowTheRegularisedLeaderTests
{
    [Fact]
    public void Play_OneOptimalExpert_LowRegret()
    {
        // 3 experts, expert 0 has loss 0 always, others have loss 1.
        int T = 100, K = 3;
        var losses = new double[T][];
        for (int t = 0; t < T; t++) losses[t] = new[] { 0.0, 1.0, 1.0 };
        double eta = Math.Sqrt(Math.Log(K) / T);
        var r = FollowTheRegularisedLeader.Play(losses, eta);
        // Best fixed expert loss = 0; algorithm regret = total <= 2*sqrt(T log K).
        Assert.True(r.TotalLoss < 2 * Math.Sqrt(T * Math.Log(K)) + 5);
        // Distribution should concentrate on expert 0 by end.
        Assert.True(r.Plays[T - 1][0] > 0.5);
    }

    [Fact]
    public void Play_StartsUniform()
    {
        var losses = new[] { new[] { 0.5, 0.5 } };
        var r = FollowTheRegularisedLeader.Play(losses, 1.0);
        Assert.Equal(0.5, r.Plays[0][0], 9);
        Assert.Equal(0.5, r.Plays[0][1], 9);
    }

    [Fact]
    public void Play_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => FollowTheRegularisedLeader.Play(null!, 0.1));
        Assert.Throws<ArgumentException>(() => FollowTheRegularisedLeader.Play(Array.Empty<double[]>(), 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FollowTheRegularisedLeader.Play(new[] { new[] { 0.0 } }, 0));
    }
}
