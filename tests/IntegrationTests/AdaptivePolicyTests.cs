using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Cognitive;
using Xunit;

namespace IntegrationTests;

public class AdaptivePolicyTests
{
    private static List<AdaptiveTrace> SampleTraces()
    {
        // Simple, deterministic offline trace set: in (family,balanced,neutral)
        // Hold consistently rewards higher than Shorten which beats Lengthen.
        var s0 = new AdaptiveState("family", "balanced", "neutral");
        var s1 = new AdaptiveState("family", "fast",     "neutral");
        return new List<AdaptiveTrace>
        {
            new(s0, AdaptiveAction.Hold,     1.0, s0, false),
            new(s0, AdaptiveAction.Hold,     1.0, s0, false),
            new(s0, AdaptiveAction.Shorten,  0.4, s1, false),
            new(s0, AdaptiveAction.Lengthen, 0.1, s0, false),
            new(s1, AdaptiveAction.Shorten,  0.7, s1, true),
            new(s1, AdaptiveAction.Hold,     0.2, s1, true),
        };
    }

    [Fact]
    public void State_Index_Is_Stable_Across_Permutations()
    {
        Assert.Equal(0, new AdaptiveState("family", "slow", "warm").ToIndex());
        Assert.Equal(26, new AdaptiveState("fan",   "fast", "urgent").ToIndex());
        // 27 unique indices total.
        var seen = new HashSet<int>();
        foreach (var a in IntentVector.Audiences)
        foreach (var p in IntentVector.Paces)
        foreach (var t in IntentVector.Tones)
            seen.Add(new AdaptiveState(a, p, t).ToIndex());
        Assert.Equal(27, seen.Count);
    }

    [Fact]
    public void Same_Traces_Same_Seed_Yield_Same_WeightsHash()
    {
        var t = SampleTraces();
        var m1 = OfflineTrainer.Train(t, seed: 42);
        var m2 = OfflineTrainer.Train(t, seed: 42);
        Assert.Equal(m1.Version.WeightsHash, m2.Version.WeightsHash);
    }

    [Fact]
    public void Different_Seed_Yields_Different_WeightsHash()
    {
        var t = SampleTraces();
        var m1 = OfflineTrainer.Train(t, seed: 42);
        var m2 = OfflineTrainer.Train(t, seed: 43);
        Assert.NotEqual(m1.Version.WeightsHash, m2.Version.WeightsHash);
    }

    [Fact]
    public void Trained_Policy_Picks_Hold_Where_Trace_Says_Hold_Wins()
    {
        var m = OfflineTrainer.Train(SampleTraces(), seed: 42);
        var s0 = new AdaptiveState("family", "balanced", "neutral");
        var p = CILBus.Predict(m, s0, seed: 1, cache: new InMemoryCognitiveInferenceCache());
        Assert.Equal(AdaptiveAction.Hold, p.Top.Value);
        // Counterfactual is the next-best action with positive gap.
        Assert.NotNull(p.Counterfactual);
        Assert.True(p.TopGap > 0);
    }

    [Fact]
    public void Pinned_Model_Same_Input_Same_Proposal_Across_Runs()
    {
        var m = OfflineTrainer.Train(SampleTraces(), seed: 42);
        var s = new AdaptiveState("learner", "slow", "warm");
        var p1 = CILBus.Predict(m, s, 7, new InMemoryCognitiveInferenceCache());
        var p2 = CILBus.Predict(m, s, 7, new InMemoryCognitiveInferenceCache());
        Assert.Equal(p1.Top.Value, p2.Top.Value);
        Assert.Equal(p1.Top.Score, p2.Top.Score);
        Assert.Equal(p1.CognitiveDigest, p2.CognitiveDigest);
    }

    [Fact]
    public void Reasons_Cite_Adaptive_Namespace_And_State()
    {
        var m = OfflineTrainer.Train(SampleTraces(), seed: 42);
        var s = new AdaptiveState("fan", "fast", "urgent");
        var p = CILBus.Predict(m, s, 1, new InMemoryCognitiveInferenceCache());
        Assert.All(p.AllScores, c =>
        {
            Assert.Contains("VL.cog.cil.adaptive.q", c.Reasons[0]);
            Assert.Contains("(fan,fast,urgent)", c.Reasons[0]);
        });
    }

    [Fact]
    public void Trace_Digest_Stable_For_Same_Trace_Set()
    {
        var d1 = OfflineTrainer.TraceDigest(SampleTraces());
        var d2 = OfflineTrainer.TraceDigest(SampleTraces());
        Assert.Equal(d1, d2);
    }

    [Fact]
    public void Invalid_State_Throws()
    {
        Assert.Throws<System.ArgumentException>(() =>
            new AdaptiveState("kids", "slow", "warm").ToIndex());
    }

    [Fact]
    public void Model_Token_Contains_AdaptivePolicy_Name()
    {
        var m = OfflineTrainer.Train(SampleTraces(), seed: 42);
        Assert.Contains("adaptive-policy", m.Version.Token);
        Assert.Equal(42L, m.Version.TrainedOnSeed);
    }

    [Fact]
    public void Empty_Trace_Set_Trains_To_Zero_Q_Table()
    {
        var m = OfflineTrainer.Train(new List<AdaptiveTrace>(), seed: 1);
        for (int s = 0; s < 27; s++)
        for (int a = 0; a < 3; a++)
            Assert.Equal(0.0, m.Q[s][a]);
    }
}
