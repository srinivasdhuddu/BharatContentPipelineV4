using System.Linq;
using SharedLibrary.Parallax;
using Xunit;

namespace IntegrationTests;

public class ParallaxDepthLayerTests
{
    [Fact]
    public void FakeDepth_Same_Inputs_Produce_Identical_Hash()
    {
        var d = new FakeDepthEstimator();
        var a = d.Estimate("shot-1", 64, 36);
        var b = d.Estimate("shot-1", 64, 36);
        Assert.Equal(a.ContentHash, b.ContentHash);
        Assert.Equal(a.Depth, b.Depth);
    }

    [Fact]
    public void FakeDepth_Different_Seeds_Produce_Different_Hash()
    {
        var d = new FakeDepthEstimator();
        var a = d.Estimate("shot-1", 64, 36);
        var b = d.Estimate("shot-2", 64, 36);
        Assert.NotEqual(a.ContentHash, b.ContentHash);
    }

    [Fact]
    public void FakeDepth_Values_Are_Normalised_To_Unit_Range()
    {
        var d = new FakeDepthEstimator();
        var m = d.Estimate("any", 32, 32);
        Assert.True(m.Depth.Min() >= 0f - 1e-6f);
        Assert.True(m.Depth.Max() <= 1f + 1e-6f);
        Assert.True(m.Depth.Max() - m.Depth.Min() > 0.5);
    }

    [Fact]
    public void Layer_Extraction_Fractions_Sum_To_One()
    {
        var d = new FakeDepthEstimator();
        var m = d.Estimate("layers", 64, 64);
        var layers = LayerExtractor.Extract(m);
        Assert.Equal(1.0, layers.FgFraction + layers.MgFraction + layers.BgFraction, 6);
    }
}

public class ParallaxCameraRigTests
{
    [Fact]
    public void Same_Seed_Produces_Byte_Equal_Path()
    {
        var a = ParallaxCameraRig.BuildPath(seed: 42, controlPoints: 6, sampleCount: 60);
        var b = ParallaxCameraRig.BuildPath(seed: 42, controlPoints: 6, sampleCount: 60);
        Assert.Equal(a.Poses.Count, b.Poses.Count);
        for (int i = 0; i < a.Poses.Count; i++)
        {
            Assert.Equal(a.Poses[i].FgDx, b.Poses[i].FgDx);
            Assert.Equal(a.Poses[i].FgDy, b.Poses[i].FgDy);
            Assert.Equal(a.Poses[i].BgDx, b.Poses[i].BgDx);
        }
    }

    [Fact]
    public void Foreground_Moves_More_Than_Background()
    {
        var path = ParallaxCameraRig.BuildPath(seed: 7, controlPoints: 6, sampleCount: 60);
        double fgMag = path.Poses.Sum(p => System.Math.Abs(p.FgDx) + System.Math.Abs(p.FgDy));
        double bgMag = path.Poses.Sum(p => System.Math.Abs(p.BgDx) + System.Math.Abs(p.BgDy));
        Assert.True(fgMag > bgMag * 1.5, $"fg={fgMag} bg={bgMag}");
    }

    [Fact]
    public void Different_Seed_Yields_Different_Path()
    {
        var a = ParallaxCameraRig.BuildPath(seed: 1, controlPoints: 6, sampleCount: 60);
        var b = ParallaxCameraRig.BuildPath(seed: 2, controlPoints: 6, sampleCount: 60);
        Assert.NotEqual(a.Poses[10].FgDx, b.Poses[10].FgDx);
    }
}

public class MarkovPacingPolicyTests
{
    private static double[,] DefaultP() => new double[,]
    {
        { 0.5, 0.4, 0.1 },
        { 0.3, 0.4, 0.3 },
        { 0.1, 0.4, 0.5 },
    };

    [Fact]
    public void Plan_Is_Seed_Deterministic()
    {
        var p1 = MarkovPacingPolicy.Plan(DefaultP(), numShots: 12, seed: 99);
        var p2 = MarkovPacingPolicy.Plan(DefaultP(), numShots: 12, seed: 99);
        Assert.Equal(p1.States, p2.States);
        Assert.Equal(p1.Lengths, p2.Lengths);
    }

    [Fact]
    public void Plan_Lengths_Match_State_Table()
    {
        var p = MarkovPacingPolicy.Plan(DefaultP(), numShots: 8, seed: 5);
        for (int i = 0; i < p.States.Length; i++)
        {
            Assert.Equal(MarkovPacingPolicy.ShotLengthsSeconds[p.States[i]], p.Lengths[i]);
        }
    }

    [Fact]
    public void Stationary_Distribution_Sums_To_One()
    {
        var p = MarkovPacingPolicy.Plan(DefaultP(), numShots: 4, seed: 1);
        Assert.Equal(1.0, p.StationaryDist.Sum(), 6);
    }
}

public class ParallaxSagaTests
{
    private static double[,] DefaultP() => new double[,]
    {
        { 0.5, 0.4, 0.1 },
        { 0.3, 0.4, 0.3 },
        { 0.1, 0.4, 0.5 },
    };

    [Fact]
    public void Plan_Is_Byte_Deterministic_For_Same_Seed()
    {
        var prompts = new[] { "intro", "body-a", "body-b", "outro" };
        var saga = new ParallaxSaga(new FakeDepthEstimator());
        var req = new ParallaxRequest("job-x", 1234, prompts, DefaultP(), 320, 180, 24);
        var a = saga.Plan(req);
        var b = saga.Plan(req);
        Assert.Equal(a.ManifestHash, b.ManifestHash);
        Assert.Equal(a.Pacing.TotalSeconds, b.Pacing.TotalSeconds);
        Assert.Equal(a.Shots.Count, b.Shots.Count);
    }

    [Fact]
    public void Different_Seed_Produces_Different_Manifest_Hash()
    {
        var prompts = new[] { "intro", "body-a", "body-b", "outro" };
        var saga = new ParallaxSaga(new FakeDepthEstimator());
        var p = DefaultP();
        var a = saga.Plan(new ParallaxRequest("job-x", 1234, prompts, p, 320, 180, 24));
        var b = saga.Plan(new ParallaxRequest("job-x", 9999, prompts, p, 320, 180, 24));
        Assert.NotEqual(a.ManifestHash, b.ManifestHash);
    }

    [Fact]
    public void Manifest_Reasons_Carry_Namespace()
    {
        var saga = new ParallaxSaga(new FakeDepthEstimator());
        var m = saga.Plan(new ParallaxRequest("j", 1, new[] { "a", "b", "c", "d" }, DefaultP(), 64, 36, 24));
        Assert.Contains(m.Reasons, r => r.Contains("VL.cog.parallax"));
        Assert.Contains(m.Reasons, r => r.Contains("manifestHash"));
    }
}
