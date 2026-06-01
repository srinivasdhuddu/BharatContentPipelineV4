using System;
using System.Linq;
using SharedLibrary.Cognitive;
using Xunit;

namespace IntegrationTests;

public class IntentBusTests
{
    [Fact]
    public void Default_Intent_Validates()
    {
        var v = IntentVector.Default.Validated();
        Assert.Equal("balanced", v.Pace);
        Assert.Equal("neutral", v.Tone);
        Assert.Equal("family", v.Audience);
    }

    [Theory]
    [InlineData("medium", "warm", "family")]
    [InlineData("slow", "joyful", "family")]
    [InlineData("slow", "warm", "kids")]
    [InlineData("",     "warm", "family")]
    public void Invalid_Intent_Throws(string pace, string tone, string aud)
    {
        Assert.Throws<ArgumentException>(() => new IntentVector(pace, tone, aud).Validated());
    }

    [Fact]
    public void Canonical_Json_Has_Sorted_Keys()
    {
        var json = new IntentVector("fast", "urgent", "fan").CanonicalJson();
        // sorted keys: audience, pace, tone.
        Assert.True(json.IndexOf("\"audience\"") < json.IndexOf("\"pace\""));
        Assert.True(json.IndexOf("\"pace\"")     < json.IndexOf("\"tone\""));
    }

    [Fact]
    public void Same_Base_Same_Intent_Yields_Same_Derived_Seed()
    {
        var d1 = IntentSeedDerivation.WithIntent(42, IntentVector.Default);
        var d2 = IntentSeedDerivation.WithIntent(42, IntentVector.Default);
        Assert.Equal(d1.Value, d2.Value);
        Assert.Equal(d1.IntentDigest, d2.IntentDigest);
    }

    [Fact]
    public void Different_Intent_Same_Base_Yields_Different_Seed()
    {
        var slow = IntentSeedDerivation.WithIntent(42, new IntentVector("slow", "warm", "family"));
        var fast = IntentSeedDerivation.WithIntent(42, new IntentVector("fast", "urgent", "fan"));
        Assert.NotEqual(slow.Value, fast.Value);
        Assert.NotEqual(slow.IntentDigest, fast.IntentDigest);
    }

    [Fact]
    public void Different_Base_Same_Intent_Yields_Different_Seed()
    {
        var a = IntentSeedDerivation.WithIntent(1, IntentVector.Default);
        var b = IntentSeedDerivation.WithIntent(2, IntentVector.Default);
        Assert.NotEqual(a.Value, b.Value);
        Assert.Equal(a.IntentDigest, b.IntentDigest); // intent digest must NOT depend on base.
    }

    [Fact]
    public void Translator_Produces_Bounded_Deltas()
    {
        foreach (var pace in IntentVector.Paces)
        foreach (var tone in IntentVector.Tones)
        foreach (var aud in IntentVector.Audiences)
        {
            var d = IntentTranslator.Translate(new IntentVector(pace, tone, aud));
            Assert.InRange(d.ParallaxPaceBias, -0.4, 0.4);
            Assert.InRange(d.ShotLanguageWarmthBias, -0.3, 0.3);
            Assert.InRange(d.DwellTimeMultiplier, 0.7, 1.3);
            Assert.Equal(aud, d.AudienceTag);
            Assert.Equal(3, d.Reasons.Count);
            Assert.All(d.Reasons, r => Assert.Contains("VL.cog.cil.intent.xlat", r));
        }
    }

    [Fact]
    public void Translator_Slow_Maps_To_Long_Dwell()
    {
        var d = IntentTranslator.Translate(new IntentVector("slow", "warm", "learner"));
        Assert.Equal(-0.4, d.ParallaxPaceBias);
        Assert.Equal(0.3,  d.ShotLanguageWarmthBias);
        Assert.Equal(1.3,  d.DwellTimeMultiplier);
    }

    [Fact]
    public void Translator_Fast_Maps_To_Short_Dwell()
    {
        var d = IntentTranslator.Translate(new IntentVector("fast", "urgent", "fan"));
        Assert.Equal( 0.4, d.ParallaxPaceBias);
        Assert.Equal(-0.3, d.ShotLanguageWarmthBias);
        Assert.Equal( 0.7, d.DwellTimeMultiplier);
    }

    [Fact]
    public void Reason_Chain_Cites_Intent_Digest_And_Derived_Seed()
    {
        var d = IntentSeedDerivation.WithIntent(99, new IntentVector("balanced", "neutral", "fan"));
        Assert.Contains("VL.cog.cil.intent.seed", d.Reason);
        Assert.Contains("base=99", d.Reason);
        Assert.Contains("derived=" + d.Value, d.Reason);
        Assert.Contains("digest=" + d.IntentDigest[..12], d.Reason);
    }

    [Fact]
    public void Total_Intent_Combinations_Are_Twenty_Seven()
    {
        var all = (from p in IntentVector.Paces
                   from t in IntentVector.Tones
                   from a in IntentVector.Audiences
                   select new IntentVector(p, t, a)).ToList();
        Assert.Equal(27, all.Count);
        // every combination yields a distinct derived seed for a given base.
        var seeds = all.Select(v => IntentSeedDerivation.WithIntent(7, v).Value).ToHashSet();
        Assert.Equal(27, seeds.Count);
    }
}
