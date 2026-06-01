using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Cognitive;
using Xunit;

namespace IntegrationTests;

public class CILBusFoundationsTests
{
    private static EchoCandidateRankerModel.Input Sample() =>
        new("monsoon-cinematic", new[] { "warm", "neutral", "urgent", "playful" });

    [Fact]
    public void Same_Inputs_Same_Prediction_Bytes()
    {
        var model = new EchoCandidateRankerModel();
        var cache1 = new InMemoryCognitiveInferenceCache();
        var cache2 = new InMemoryCognitiveInferenceCache();
        var p1 = CILBus.Predict(model, Sample(), seed: 42, cache: cache1);
        var p2 = CILBus.Predict(model, Sample(), seed: 42, cache: cache2);
        Assert.Equal(p1.CognitiveDigest, p2.CognitiveDigest);
        Assert.Equal(p1.Top.Score, p2.Top.Score);
        Assert.Equal(p1.Top.Value, p2.Top.Value);
        Assert.Equal(p1.AllScores.Count, p2.AllScores.Count);
        for (int i = 0; i < p1.AllScores.Count; i++)
            Assert.Equal(p1.AllScores[i].Score, p2.AllScores[i].Score);
    }

    [Fact]
    public void Different_Seed_Produces_Different_Prediction()
    {
        var model = new EchoCandidateRankerModel();
        var cache = new InMemoryCognitiveInferenceCache();
        var p1 = CILBus.Predict(model, Sample(), seed: 1, cache: cache);
        var p2 = CILBus.Predict(model, Sample(), seed: 2, cache: cache);
        Assert.NotEqual(p1.CognitiveDigest, p2.CognitiveDigest);
    }

    [Fact]
    public void Cache_Hit_On_Second_Identical_Call()
    {
        var model = new EchoCandidateRankerModel();
        var cache = new InMemoryCognitiveInferenceCache();
        CILBus.Predict(model, Sample(), seed: 7, cache: cache);
        CILBus.Predict(model, Sample(), seed: 7, cache: cache);
        Assert.Equal(1, cache.HitCount);
        Assert.Equal(1, cache.MissCount);
    }

    [Fact]
    public void Counterfactual_Is_Top_Two_With_Positive_Gap()
    {
        var model = new EchoCandidateRankerModel();
        var cache = new InMemoryCognitiveInferenceCache();
        var p = CILBus.Predict(model, Sample(), seed: 11, cache: cache);
        Assert.NotNull(p.Counterfactual);
        Assert.True(p.Top.Score >= p.Counterfactual!.Score);
        Assert.True(p.TopGap >= 0.0);
    }

    [Fact]
    public void All_Candidates_Ranked_Descending_By_Score()
    {
        var model = new EchoCandidateRankerModel();
        var cache = new InMemoryCognitiveInferenceCache();
        var p = CILBus.Predict(model, Sample(), seed: 99, cache: cache);
        for (int i = 1; i < p.AllScores.Count; i++)
            Assert.True(p.AllScores[i - 1].Score >= p.AllScores[i].Score);
    }

    [Fact]
    public void Reason_Contains_Namespace_And_Digest_Prefix()
    {
        var model = new EchoCandidateRankerModel();
        var cache = new InMemoryCognitiveInferenceCache();
        var p = CILBus.Predict(model, Sample(), seed: 3, cache: cache);
        Assert.Contains("VL.cog.cil.bus", p.Reason);
        Assert.Contains(p.CognitiveDigest[..16], p.Reason);
    }

    [Fact]
    public void Different_Model_Version_Different_Cache_Key()
    {
        var ma = new EchoCandidateRankerModel(semVer: "1.0.0");
        var mb = new EchoCandidateRankerModel(semVer: "1.0.1");
        var input = Sample();
        var canA = ma.CanonicalInput(input);
        var canB = mb.CanonicalInput(input);
        Assert.Equal(canA, canB); // input bytes are model-agnostic
        var keyA = CILBus.CacheKey(ma.Version, canA, 0);
        var keyB = CILBus.CacheKey(mb.Version, canB, 0);
        Assert.NotEqual(keyA, keyB);
    }

    [Fact]
    public void Frozen_Privacy_Gate_Returns_Frozen_Prediction()
    {
        var model = new EchoCandidateRankerModel();
        var cache = new InMemoryCognitiveInferenceCache();
        var gate = new FrozenGate();
        var p = CILBus.Predict(model, Sample(), seed: 1, cache: cache, privacyGate: gate, privacyScope: "exhausted");
        Assert.True(double.IsNaN(p.Top.Score));
        Assert.Contains("frozen", p.Reason);
        Assert.Equal("", p.CognitiveDigest);
    }

    [Fact]
    public void Cache_Key_Stable_For_Equal_Inputs()
    {
        var model = new EchoCandidateRankerModel();
        var input = Sample();
        var k1 = CILBus.CacheKey(model.Version, model.CanonicalInput(input), 5);
        var k2 = CILBus.CacheKey(model.Version, model.CanonicalInput(input), 5);
        Assert.Equal(k1, k2);
    }

    [Fact]
    public void Empty_Candidates_Throws()
    {
        var model = new EchoCandidateRankerModel();
        var cache = new InMemoryCognitiveInferenceCache();
        var bad = new EchoCandidateRankerModel.Input("t", Array.Empty<string>());
        Assert.Throws<ArgumentException>(() => CILBus.Predict(model, bad, 1, cache));
    }

    private sealed class FrozenGate : IPrivacyGate
    {
        public bool Allow(string scope, out string reason)
        {
            reason = $"VL.cog.cil.privacy frozen scope={scope}";
            return false;
        }
    }
}
