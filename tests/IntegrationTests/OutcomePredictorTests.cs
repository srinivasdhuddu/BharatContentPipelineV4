using System;
using System.Linq;
using SharedLibrary.Cognitive;
using Xunit;

namespace IntegrationTests;

public class OutcomePredictorTests
{
    private static OutcomeInput Sample(string audience = "family") => new(
        RecipeHash: "rrrr".PadRight(64, 'r'),
        MultilingualHash: "mmmm".PadRight(64, 'm'),
        ParallaxHash: "pppp".PadRight(64, 'p'),
        CinematicHash: "cccc".PadRight(64, 'c'),
        Audience: audience);

    [Fact]
    public void Same_Inputs_Same_Engagement_Triple_Bit_Exact()
    {
        var m = new OutcomePredictorModel();
        var c1 = new InMemoryCognitiveInferenceCache();
        var c2 = new InMemoryCognitiveInferenceCache();
        var p1 = CILBus.Predict(m, Sample(), seed: 42, cache: c1);
        var p2 = CILBus.Predict(m, Sample(), seed: 42, cache: c2);
        Assert.Equal(p1.Top.Value.PredictedRetention, p2.Top.Value.PredictedRetention);
        Assert.Equal(p1.Top.Value.PredictedShares, p2.Top.Value.PredictedShares);
        Assert.Equal(p1.Top.Value.PredictedQuality, p2.Top.Value.PredictedQuality);
        Assert.Equal(p1.CognitiveDigest, p2.CognitiveDigest);
    }

    [Fact]
    public void All_Three_Heads_Are_In_Unit_Interval()
    {
        var m = new OutcomePredictorModel();
        var p = CILBus.Predict(m, Sample(), seed: 1, cache: new InMemoryCognitiveInferenceCache());
        var v = p.Top.Value;
        Assert.InRange(v.PredictedRetention, 0.0, 1.0);
        Assert.InRange(v.PredictedShares, 0.0, 1.0);
        Assert.InRange(v.PredictedQuality, 0.0, 1.0);
    }

    [Fact]
    public void Counterfactual_Is_A_Different_Audience_Score()
    {
        var m = new OutcomePredictorModel();
        var p = CILBus.Predict(m, Sample("family"), seed: 1, cache: new InMemoryCognitiveInferenceCache());
        Assert.NotNull(p.Counterfactual);
        // top != counterfactual because audiences have distinct heads.
        Assert.NotEqual(p.Top.Value.PredictedRetention, p.Counterfactual!.Value.PredictedRetention);
    }

    [Fact]
    public void Tampering_With_RecipeHash_Flips_Score_At_Least_1e3()
    {
        var m = new OutcomePredictorModel();
        var clean = CILBus.Predict(m, Sample(), 1, new InMemoryCognitiveInferenceCache());
        var tampered = Sample() with { RecipeHash = "0".PadRight(64, '0') };
        var dirty = CILBus.Predict(m, tampered, 1, new InMemoryCognitiveInferenceCache());
        var dr = Math.Abs(clean.Top.Value.PredictedRetention - dirty.Top.Value.PredictedRetention);
        Assert.True(dr >= 1e-3, $"sensitivity too small: {dr}");
        Assert.NotEqual(clean.CognitiveDigest, dirty.CognitiveDigest);
    }

    [Fact]
    public void Different_Audience_Same_Hashes_Different_TopValue()
    {
        var m = new OutcomePredictorModel();
        var pFamily = CILBus.Predict(m, Sample("family"), 1, new InMemoryCognitiveInferenceCache());
        var pFan    = CILBus.Predict(m, Sample("fan"),    1, new InMemoryCognitiveInferenceCache());
        Assert.NotEqual(pFamily.Top.Value.PredictedRetention, pFan.Top.Value.PredictedRetention);
    }

    [Fact]
    public void All_Three_Audiences_Are_In_AllScores()
    {
        var m = new OutcomePredictorModel();
        var p = CILBus.Predict(m, Sample(), 1, new InMemoryCognitiveInferenceCache());
        Assert.Equal(3, p.AllScores.Count);
        // Every reason carries the audience tag.
        var auds = p.AllScores.Select(c => c.Reasons[0]).ToList();
        Assert.Contains(auds, r => r.Contains("audience=family"));
        Assert.Contains(auds, r => r.Contains("audience=learner"));
        Assert.Contains(auds, r => r.Contains("audience=fan"));
    }

    [Fact]
    public void Empty_RecipeHash_Throws()
    {
        var m = new OutcomePredictorModel();
        Assert.Throws<ArgumentException>(() =>
            CILBus.Predict(m, new OutcomeInput("", "m", "p", "c", "family"), 1, new InMemoryCognitiveInferenceCache()));
    }

    [Fact]
    public void Cache_Hits_On_Identical_Repeat_Call()
    {
        var m = new OutcomePredictorModel();
        var cache = new InMemoryCognitiveInferenceCache();
        CILBus.Predict(m, Sample(), 1, cache);
        CILBus.Predict(m, Sample(), 1, cache);
        Assert.Equal(1, cache.HitCount);
    }
}
