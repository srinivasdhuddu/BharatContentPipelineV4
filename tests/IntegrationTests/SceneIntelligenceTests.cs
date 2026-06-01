using SceneIntelligenceService.Services;
using SharedLibrary.Enums;
using SharedLibrary.Models.World;

namespace IntegrationTests;

public class SceneIntelligenceTests
{
    // ─── Helpers ─────────────────────────────────────────────────────────────
    private static ScriptLayer Script(params (string id, int idx, string text)[] scenes)
    {
        var list = scenes.Select(s => new Scene(s.id, s.idx, s.text, s.idx * 5.0, 5.0)).ToList();
        return new ScriptLayer(list, Array.Empty<Beat>(), Array.Empty<EmotionArcPoint>());
    }

    private static (IReasoningEngine r, IContinuityEngine c, IPlanBuilder p, INeuralStoryboardCache n) Build()
    {
        var v = new SeededVerbOntology();
        var r = new DeterministicReasoningEngine(v);
        var c = new DefaultContinuityEngine();
        var cost = new FixedRateCostEstimator();
        var p = new DefaultPlanBuilder(cost);
        var n = new InMemoryNeuralStoryboardCache();
        return (r, c, p, n);
    }

    // ─── VerbOntology ────────────────────────────────────────────────────────
    [Fact]
    public void VerbOntology_resolves_known_verb_and_falls_back_for_unknown()
    {
        IVerbOntology v = new SeededVerbOntology();

        v.Resolve("run").Intensity.Should().Be(MovementIntensity.Vigorous);
        v.Resolve("run").RequiresPhysics.Should().BeTrue();

        var unknown = v.Resolve("floobulate");
        unknown.Intensity.Should().Be(MovementIntensity.Still);
        unknown.Verb.Should().Be("floobulate"); // echoes back for provenance
    }

    // ─── Reasoning ───────────────────────────────────────────────────────────
    [Fact]
    public void Reasoning_extracts_weather_time_and_emotion_from_text()
    {
        var (r, _, _, _) = Build();
        var script = Script(
            ("s1", 0, "A calm dawn in the village. Farmer Ram walks toward the field."),
            ("s2", 1, "Suddenly rain falls. Ram runs under a tree, afraid."));

        var reasoning = r.Reason(script);

        reasoning.PerScene.Should().ContainKeys("s1", "s2");

        var s1 = reasoning.PerScene["s1"];
        s1.Weather.Should().Be(WeatherState.Clear);
        s1.TimeOfDay.Should().Be(TimeOfDay.Dawn);
        s1.DominantEmotion.Should().Be(EmotionTag.Calm);
        s1.Environment.Should().Be("village");
        s1.Verbs.Should().ContainSingle(v => v.Verb == "walks");

        var s2 = reasoning.PerScene["s2"];
        s2.Weather.Should().Be(WeatherState.LightRain);
        s2.DominantEmotion.Should().Be(EmotionTag.Fear);
        s2.Movement.Should().Be(MovementIntensity.Vigorous);  // "runs"
        s2.RequiresPhysics.Should().BeTrue();                 // rain or "run"
    }

    [Fact]
    public void Reasoning_is_deterministic_for_same_input()
    {
        var (r, _, _, _) = Build();
        var script = Script(("s1", 0, "Ram walks at noon. He prays."));

        var a = r.Reason(script);
        var b = r.Reason(script);

        a.PerScene["s1"].Should().BeEquivalentTo(b.PerScene["s1"]);
    }

    // ─── Continuity ──────────────────────────────────────────────────────────
    [Fact]
    public void Continuity_propagates_wet_ground_after_rain()
    {
        var (r, c, _, _) = Build();
        var script = Script(
            ("s1", 0, "Heavy rain drenches the village."),
            ("s2", 1, "Ram walks through the field afterward."));
        var reasoning = r.Reason(script);

        var continuity = c.BuildEdges(script, reasoning);

        continuity.Edges.Should().HaveCount(1);
        var e = continuity.Edges[0];
        e.FromSceneId.Should().Be("s1");
        e.ToSceneId.Should().Be("s2");
        e.CarriedState.Should().ContainKey("ground").WhoseValue.Should().Be("wet");
        e.Transition.Should().Be(TransitionHint.WeatherBridge);
    }

    [Fact]
    public void Continuity_marks_vigorous_characters_as_fatigued()
    {
        var (r, c, _, _) = Build();
        var script = Script(
            ("s1", 0, "Ram sprints across the field."),
            ("s2", 1, "Ram sits at the temple."));
        var reasoning = r.Reason(script);

        var continuity = c.BuildEdges(script, reasoning);

        continuity.Edges.Should().HaveCount(1);
        continuity.Edges[0].CharacterState.Values.Should().Contain("fatigued");
    }

    // ─── PlanBuilder / PlanDiff ──────────────────────────────────────────────
    [Fact]
    public void Plan_marks_missing_assets_when_no_existing_library()
    {
        var (r, c, p, _) = Build();
        var script = Script(("s1", 0, "Ram walks in the village at dawn."));
        var reasoning = r.Reason(script);
        var continuity = c.BuildEdges(script, reasoning);

        var result = p.Build(script, reasoning, continuity, style: null, existingAssets: null);

        result.MissingCount.Should().BeGreaterThan(0);
        result.ReuseCount.Should().Be(0);
        result.Plan.Items.Should().OnlyContain(i => i.State == PlanItemState.Missing);
        result.Plan.EstimatedCostUsd.Should().BeGreaterThan(0m);
        result.Plan.Status.Should().Be(PlanStatus.Draft);
    }

    [Fact]
    public void Plan_reuses_existing_asset_when_style_match_high_else_regenerates()
    {
        var (r, c, p, _) = Build();
        var script = Script(("s1", 0, "Ram walks in the village."));
        var reasoning = r.Reason(script);
        var continuity = c.BuildEdges(script, reasoning);

        var ramAssetId = Guid.NewGuid();
        var villageAssetId = Guid.NewGuid();
        var existing = new List<ExistingAssetCandidate>
        {
            new(ramAssetId,     "character",   "Ram",     Nativity: null, Tags: new[]{"character"}, StyleMatch: 0.92),
            new(villageAssetId, "environment", "village", Nativity: null, Tags: new[]{"env"},        StyleMatch: 0.50),
        };

        var result = p.Build(script, reasoning, continuity, style: null, existingAssets: existing);

        var ramItem = result.Plan.Items.Single(i => i.Name == "Ram" && i.Category == "character");
        ramItem.State.Should().Be(PlanItemState.Reuse);
        ramItem.ResolvedAssetId.Should().Be(ramAssetId);

        var envItem = result.Plan.Items.Single(i => i.Category == "environment");
        envItem.State.Should().Be(PlanItemState.Regenerate);
        envItem.ResolvedAssetId.Should().Be(villageAssetId);
        envItem.StyleMatch.Should().BeApproximately(0.50, 1e-9);

        result.ReuseCount.Should().Be(1);
        result.RegenerateCount.Should().Be(1);
    }

    [Fact]
    public void Plan_cost_drops_with_higher_reuse()
    {
        var (r, c, p, _) = Build();
        var script = Script(("s1", 0, "Ram walks in the village."));
        var reasoning = r.Reason(script);
        var continuity = c.BuildEdges(script, reasoning);

        var noReuse = p.Build(script, reasoning, continuity, null, null).Plan.EstimatedCostUsd;

        var existing = new List<ExistingAssetCandidate>
        {
            new(Guid.NewGuid(), "character",   "Ram",     null, new[]{"c"}, 0.95),
            new(Guid.NewGuid(), "environment", "village", null, new[]{"e"}, 0.95),
        };
        var highReuse = p.Build(script, reasoning, continuity, null, existing).Plan.EstimatedCostUsd;

        highReuse.Should().BeLessThan(noReuse);
    }

    // ─── Neural Storyboard Cache ─────────────────────────────────────────────
    [Fact]
    public void Nsc_returns_hit_for_near_identical_worldstate_and_miss_for_different()
    {
        var (r, _, _, n) = Build();

        var sA = Script(("s1", 0, "Ram walks in the village at dawn, calm and hopeful."));
        var wsA = new WorldState(Guid.NewGuid(), 1, null, "", DateTime.UtcNow, RenderMode.Parallax2_5D,
            Script: sA, Reasoning: r.Reason(sA));
        n.Register(wsA);

        // Same script → near-1.0 similarity → hit.
        var probeSame = new WorldState(Guid.NewGuid(), 1, null, "", DateTime.UtcNow, RenderMode.Parallax2_5D,
            Script: sA, Reasoning: r.Reason(sA));
        var sameHit = n.Lookup(probeSame);
        sameHit.Hit.Should().BeTrue();
        sameHit.MatchedJobId.Should().Be(wsA.JobId);
        sameHit.Score.Should().BeGreaterOrEqualTo(0.92);

        // Totally different vocabulary → below threshold → miss.
        var sB = Script(("s1", 0, "Astronauts repair a satellite orbiting Jupiter during a meteor shower."));
        var probeDiff = new WorldState(Guid.NewGuid(), 1, null, "", DateTime.UtcNow, RenderMode.Parallax2_5D,
            Script: sB, Reasoning: r.Reason(sB));
        var missLookup = n.Lookup(probeDiff);
        missLookup.Hit.Should().BeFalse();
        missLookup.Score.Should().BeLessThan(0.92);
    }

    [Fact]
    public void Nsc_empty_cache_returns_miss()
    {
        var (r, _, _, n) = Build();
        var s = Script(("s1", 0, "Anything goes here."));
        var ws = new WorldState(Guid.NewGuid(), 1, null, "", DateTime.UtcNow, RenderMode.Slideshow,
            Script: s, Reasoning: r.Reason(s));

        var result = n.Lookup(ws);

        result.Hit.Should().BeFalse();
        result.Score.Should().Be(0.0);
        n.Count.Should().Be(0);
    }

    // ─── Cost estimator ──────────────────────────────────────────────────────
    [Fact]
    public void CostEstimator_uses_fixed_rates_by_category()
    {
        ICostEstimator cost = new FixedRateCostEstimator();

        cost.EstimateItem("image").Should().Be(0.04m);
        cost.EstimateItem("character").Should().Be(0.03m);
        cost.EstimateItem("voice", durationSec: 5).Should().Be(0.10m);
        cost.EstimateItem("video", durationSec: 3).Should().Be(0.60m);
    }
}
