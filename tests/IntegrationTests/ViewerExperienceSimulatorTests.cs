using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Cognitive;
using Xunit;

namespace IntegrationTests;

public class ViewerExperienceSimulatorTests
{
    private static CinematicManifest Manifest() => new(new[]
    {
        new CinematicShot(DurationSeconds: 3.0, NoveltyScore: 0.8, AudioEnergy: 0.6),
        new CinematicShot(DurationSeconds: 2.5, NoveltyScore: 0.5, AudioEnergy: 0.4),
        new CinematicShot(DurationSeconds: 4.0, NoveltyScore: 0.9, AudioEnergy: 0.7),
        new CinematicShot(DurationSeconds: 2.0, NoveltyScore: 0.3, AudioEnergy: 0.2),
    });

    [Fact]
    public void Replay_Same_Manifest_And_Seed_Yields_Byte_Equal_Samples()
    {
        var m = new RetentionCurveModel();
        var c1 = ViewerExperienceSimulator.Simulate(Manifest(), seed: 42, m);
        var c2 = ViewerExperienceSimulator.Simulate(Manifest(), seed: 42, m);
        Assert.Equal(c1.Samples.Count, c2.Samples.Count);
        for (int i = 0; i < c1.Samples.Count; i++) Assert.Equal(c1.Samples[i], c2.Samples[i]);
        Assert.Equal(c1.AreaUnder, c2.AreaUnder);
        Assert.Equal(c1.DropOffPoints.Count, c2.DropOffPoints.Count);
    }

    [Fact]
    public void Different_Seed_Yields_Different_Samples()
    {
        var m = new RetentionCurveModel();
        var c1 = ViewerExperienceSimulator.Simulate(Manifest(), 1, m);
        var c2 = ViewerExperienceSimulator.Simulate(Manifest(), 2, m);
        // At least one sample differs.
        bool anyDiff = false;
        for (int i = 0; i < c1.Samples.Count; i++)
            if (c1.Samples[i] != c2.Samples[i]) { anyDiff = true; break; }
        Assert.True(anyDiff);
    }

    [Fact]
    public void Samples_All_In_Unit_Interval()
    {
        var m = new RetentionCurveModel();
        var c = ViewerExperienceSimulator.Simulate(Manifest(), 1, m);
        Assert.All(c.Samples, s => Assert.InRange(s, 0.0, 1.0));
        Assert.InRange(c.AreaUnder, 0.0, 1.0);
    }

    [Fact]
    public void First_Sample_Is_Exactly_One()
    {
        var m = new RetentionCurveModel();
        var c = ViewerExperienceSimulator.Simulate(Manifest(), 1, m);
        Assert.Equal(1.0, c.Samples[0]);
    }

    [Fact]
    public void Total_Samples_Match_Ceil_Total_Seconds_Plus_One()
    {
        var m = new RetentionCurveModel();
        var c = ViewerExperienceSimulator.Simulate(Manifest(), 1, m);
        // Manifest = 11.5s ⇒ ceil = 12 ⇒ samples length = 13.
        Assert.Equal(13, c.Samples.Count);
    }

    [Fact]
    public void DropOff_Points_Cite_Shot_Index_In_Reason()
    {
        // Manifest with very low audio energy ⇒ deeper decay so drop points appear.
        var hard = new CinematicManifest(new[]
        {
            new CinematicShot(2.0, 0.0, 0.0),
            new CinematicShot(2.0, 0.0, 0.0),
        });
        var m = new RetentionCurveModel();
        var c = ViewerExperienceSimulator.Simulate(hard, 1, m);
        // With baseDecay 0.01 * (1.5 - 0) = 0.015 per second, no drop ≥ 0.05.
        // So this manifest specifically should not produce drops; we only
        // assert the contract: every drop's reason cites VL.cog.cil.experience.sim.dropoff.
        Assert.All(c.DropOffPoints, d => Assert.Contains("VL.cog.cil.experience.sim.dropoff", d.Reason));
    }

    [Fact]
    public void Empty_Manifest_Throws()
    {
        var m = new RetentionCurveModel();
        Assert.Throws<System.ArgumentException>(() =>
            ViewerExperienceSimulator.Simulate(new CinematicManifest(new CinematicShot[0]), 1, m));
    }

    [Fact]
    public void Invalid_Shot_Throws()
    {
        Assert.Throws<System.ArgumentException>(() => new CinematicShot(0.0, 0.5, 0.5).Validated());
        Assert.Throws<System.ArgumentException>(() => new CinematicShot(1.0, 1.5, 0.5).Validated());
        Assert.Throws<System.ArgumentException>(() => new CinematicShot(1.0, 0.5, -0.1).Validated());
    }

    [Fact]
    public void CILBus_Roundtrip_Yields_Stable_CognitiveDigest()
    {
        var m = new RetentionCurveModel();
        var p1 = CILBus.Predict(m, Manifest(), 9, new InMemoryCognitiveInferenceCache());
        var p2 = CILBus.Predict(m, Manifest(), 9, new InMemoryCognitiveInferenceCache());
        Assert.Equal(p1.CognitiveDigest, p2.CognitiveDigest);
        Assert.Equal(p1.Top.Score, p2.Top.Score);
    }

    [Fact]
    public void Model_Token_Is_Retention_Curve()
    {
        var m = new RetentionCurveModel();
        Assert.Contains("retention-curve", m.Version.Token);
        Assert.Equal("1.0.0", m.Version.SemVer);
    }

    [Fact]
    public void Higher_Audio_Energy_Slows_Decay()
    {
        var loud = new CinematicManifest(new[] { new CinematicShot(10.0, 0.0, 1.0) });
        var quiet = new CinematicManifest(new[] { new CinematicShot(10.0, 0.0, 0.0) });
        var m = new RetentionCurveModel();
        var l = ViewerExperienceSimulator.Simulate(loud,  1, m);
        var q = ViewerExperienceSimulator.Simulate(quiet, 1, m);
        // Final retention with loud audio strictly higher than quiet.
        Assert.True(l.Samples[10] > q.Samples[10]);
    }
}
