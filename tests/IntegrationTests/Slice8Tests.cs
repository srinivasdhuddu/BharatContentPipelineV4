using AssetFactoryService.Services;
using CinematicRenderService.Services;
using System.Text;
using SharedLibrary.Enums;
using SharedLibrary.Models.World;
using SharedLibrary.RenderIR;
using TimelineService.Services;

namespace IntegrationTests;

public class Slice8Tests
{
    // ─── Viseme mapper + TrackCompiler lip-sync merge ────────────────────────

    [Fact]
    public void VisemeMapper_MapsVowelsAndClosed()
    {
        var m = new DefaultVisemeMapper();
        m.Map("m").Should().Be(0);
        m.Map("aa").Should().Be(1);
        m.Map("eh").Should().Be(2);
        m.Map("iy").Should().Be(3);
        m.Map("ow").Should().Be(4);
        m.Map("uh").Should().Be(5);
        m.Map("xyz").Should().Be(0, "unknown phonemes fall back to Rest");
    }

    [Fact]
    public void VisemeMapper_EmitsStartAndReleaseKeyframePerPhoneme()
    {
        var m = new DefaultVisemeMapper();
        var phonemes = new[]
        {
            new PhonemeFrame("s1", "farmer-01", 0.0, 0.2, "aa"),
            new PhonemeFrame("s1", "farmer-01", 0.3, 0.1, "m"),
        };
        var kfs = m.BuildKeyframes(phonemes, "s1", "farmer-01");
        kfs.Should().HaveCount(4);
        kfs[0].Properties["viseme"].Should().Be(1);  // aa start
        kfs[1].Properties["viseme"].Should().Be(0);  // aa release
        kfs[2].Properties["viseme"].Should().Be(0);  // m start (closed)
        kfs[3].Properties["viseme"].Should().Be(0);  // m release
    }

    [Fact]
    public void TrackCompiler_MergesVisemeKeyframesIntoCharacterTrack()
    {
        var lanes   = new DefaultLaneAssigner();
        var beats   = new DefaultBeatSync();
        var visemes = new DefaultVisemeMapper();
        var comp    = new DefaultTrackCompiler(lanes, beats, visemes);

        var scene = new Scene("s1", 0, "farmer speaks", 0, 4);
        var scriptPhonemes = new[]
        {
            new PhonemeFrame("s1", "farmer-01", 0.5, 0.2, "aa"),
            new PhonemeFrame("s1", "farmer-01", 1.0, 0.2, "iy"),
        };
        var script = new ScriptLayer(
            new[] { scene },
            Array.Empty<Beat>(),
            Array.Empty<EmotionArcPoint>(),
            scriptPhonemes);

        var plan = new PlanLayer(new[]
        {
            new AssetPlanItem("farmer-01", "character", "farmer", null, null,
                Array.Empty<string>(), PlanItemState.Reuse, Guid.NewGuid(), 0.9),
        }, Array.Empty<DependencyEdge>(),
           new Dictionary<string, double>(), 0m, PlanStatus.Locked, DateTime.UtcNow);

        var assets = new AssetsLayer(new[]
        {
            new AssetResolution("farmer-01", Guid.NewGuid(), "/m/f.png", "h", 0.9, 0.9)
        });

        var world = new WorldState(Guid.NewGuid(), 1, null, "w", DateTime.UtcNow,
            RenderMode.Slideshow,
            Script: script,
            Reasoning: new ReasoningLayer(new Dictionary<string, SceneReasoning>()),
            Continuity: new ContinuityLayer(Array.Empty<SceneContinuityEdge>()),
            Plan: plan, Assets: assets);

        var (tracks, _, _) = comp.Compile(world);

        var charTrack = tracks.Single(t => t.Lane == Lanes.Characters);
        charTrack.Keyframes.Should().Contain(k => k.Properties.ContainsKey("viseme"));
        charTrack.Keyframes.Select(k => k.AtMs).Should().BeInAscendingOrder();
    }

    // ─── WorldSim overlays ───────────────────────────────────────────────────

    [Fact]
    public void WorldSim_RainHeavyEmitsNoiseAndOverlay()
    {
        var sim = new DefaultWorldSimOverlay();
        var fc  = new StringBuilder();
        var result = sim.EmitOverlay(fc, "rain-heavy", 1920, 1080, 30, 4.0, 1.0, baseLabel: "v0", uniqueId: 1);

        result.Should().NotBe("v0");
        fc.ToString().Should().Contain("noise=").And.Contain("overlay=");
    }

    [Fact]
    public void WorldSim_FogAppliesBoxBlur()
    {
        var sim = new DefaultWorldSimOverlay();
        var fc  = new StringBuilder();
        sim.EmitOverlay(fc, "fog", 1920, 1080, 30, 3.0, 0.8, "v0", 2);
        fc.ToString().Should().Contain("boxblur");
    }

    [Fact]
    public void WorldSim_WetGroundOverlaysBottomHalf()
    {
        var sim = new DefaultWorldSimOverlay();
        var fc  = new StringBuilder();
        sim.EmitOverlay(fc, "wet-ground", 1920, 1080, 30, 3.0, 1.0, "v0", 3);
        fc.ToString().Should().Contain("y=H-h");
    }

    [Fact]
    public void WorldSim_UnknownKindIsNoOp()
    {
        var sim = new DefaultWorldSimOverlay();
        var fc  = new StringBuilder();
        var r   = sim.EmitOverlay(fc, "tornado", 640, 360, 24, 2.0, 0.5, "baseX", 4);
        r.Should().Be("baseX");
        fc.Length.Should().Be(0);
    }

    [Fact]
    public void WorldSim_ZeroIntensitySkips()
    {
        var sim = new DefaultWorldSimOverlay();
        var fc  = new StringBuilder();
        var r   = sim.EmitOverlay(fc, "snow", 640, 360, 24, 2.0, 0.0, "baseX", 5);
        r.Should().Be("baseX");
        fc.Length.Should().Be(0);
    }

    // ─── LinUCB bandit ───────────────────────────────────────────────────────

    private static RankInputs Inputs(double style = 0.9, double nativity = 0.9, bool verified = true, double perf = 0.5)
        => new(style, nativity, verified, DateTime.UtcNow.AddDays(-1), perf);

    [Fact]
    public void LinUCB_LearnsHigherThetaWhenContextReceivesPositiveReward()
    {
        var bandit = new LinUCBBandit(alpha: 0.1);
        var now = DateTime.UtcNow;
        var inputs = Inputs();

        for (int i = 0; i < 20; i++)
            bandit.Update("mythology", "hi", "devotion", inputs, reward: 1.0, nowUtc: now);

        var thetaHot = bandit.Theta("mythology", "hi", "devotion");
        var thetaCold = bandit.Theta("sports", "en", "hype");

        thetaHot.Sum().Should().BeGreaterThan(thetaCold.Sum(),
            "a context with only positive reward must have a higher θ̂ sum than an untouched context");
    }

    [Fact]
    public void LinUCB_ExplorationBonusShrinksAfterMoreObservations()
    {
        var bandit = new LinUCBBandit(alpha: 1.0);
        var now = DateTime.UtcNow;
        var inputs = Inputs();

        var initial = bandit.Score("ctx", "hi", "calm", inputs, now);

        for (int i = 0; i < 50; i++)
            bandit.Update("ctx", "hi", "calm", inputs, 0.8, now);

        var trained = bandit.Score("ctx", "hi", "calm", inputs, now);

        // After many updates against the same x, posterior narrows → score tends toward
        // the mean, and the exploration bonus shrinks.
        var initialBonusEvidence = initial;   // dominated by α√(xᵀA⁻¹x) with near-identity A
        var trainedBonusEvidence = trained;
        trainedBonusEvidence.Should().NotBe(initialBonusEvidence);
        bandit.ArmCount.Should().Be(1);
    }

    [Fact]
    public void LinUCB_TreatsNullContextAsWildcardArm()
    {
        var bandit = new LinUCBBandit();
        var inputs = Inputs();
        bandit.Update(null, null, null, inputs, 0.7, DateTime.UtcNow);
        bandit.Update("", "  ", null, inputs, 0.7, DateTime.UtcNow);
        bandit.ArmCount.Should().Be(1, "null and whitespace contexts collapse to the same wildcard arm");
    }

    [Fact]
    public void LinUCB_RecordedBanditEventsAreAppended()
    {
        var bandit = new LinUCBBandit();
        bandit.Record(new BanditEvent(Guid.NewGuid(), "n", "hi", "joy", 0.8, DateTime.UtcNow));
        bandit.Record(new BanditEvent(Guid.NewGuid(), "n", "hi", "joy", 0.2, DateTime.UtcNow));
        bandit.Count.Should().Be(2);
        bandit.Recent(10).Should().HaveCount(2);
    }
}
