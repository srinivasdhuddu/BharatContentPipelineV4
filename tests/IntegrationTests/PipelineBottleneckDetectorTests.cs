using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.4: pipeline-stage bottleneck detector.</summary>
public class PipelineBottleneckDetectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static StageTimingSample S(string stage, long ms, double hoursAgo = 1.0) =>
        new(Guid.NewGuid(), stage, ms, Now.AddHours(-hoursAgo));

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_empty_report()
    {
        var r = PipelineBottleneckDetector.Detect(
            Array.Empty<StageTimingSample>(), Now);

        r.TotalSamples.Should().Be(0);
        r.IdentifiedBottleneck.Should().BeNull();
        r.Statistics.Should().BeEmpty();
        r.RankedByMean.Should().BeEmpty();
        r.RankedByP95.Should().BeEmpty();
        r.RankedByTotalImpact.Should().BeEmpty();
        r.WindowEnd.Should().Be(Now);
    }

    [Fact]
    public void All_stages_below_min_samples_yields_empty_report()
    {
        // 4 samples, each on a DIFFERENT stage, threshold = 5
        var samples = new[]
        {
            S("script_gen", 1000),
            S("voice_synth", 2000),
            S("scene_gen", 3000),
            S("render", 4000),
        };

        var r = PipelineBottleneckDetector.Detect(samples, Now,
            new BottleneckPolicy(MinSamplesPerStage: 5));

        r.Statistics.Should().BeEmpty();
        r.IdentifiedBottleneck.Should().BeNull();
    }

    // ─── Window filtering ──────────────────────────────────────────────

    [Fact]
    public void Stale_samples_outside_window_filtered()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 10; i++) samples.Add(S("render", 5000, hoursAgo: 100)); // way outside 24h
        for (var i = 0; i < 5;  i++) samples.Add(S("render", 1000, hoursAgo: 1));   // fresh

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.TotalSamples.Should().Be(5);
        r.Statistics["render"].SampleCount.Should().Be(5);
        r.Statistics["render"].MeanMs.Should().Be(1000);
    }

    [Fact]
    public void Future_dated_samples_filtered()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("render", 9999, hoursAgo: -2)); // future
        for (var i = 0; i < 5; i++) samples.Add(S("render", 100,  hoursAgo: 1));  // valid

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.Statistics["render"].SampleCount.Should().Be(5);
        r.Statistics["render"].MeanMs.Should().Be(100);
    }

    [Fact]
    public void Zero_or_negative_durations_filtered()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 3; i++) samples.Add(S("render", 0));
        for (var i = 0; i < 3; i++) samples.Add(S("render", -100));
        for (var i = 0; i < 5; i++) samples.Add(S("render", 1000));

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.Statistics["render"].SampleCount.Should().Be(5);
    }

    // ─── Statistics correctness ────────────────────────────────────────

    [Fact]
    public void Mean_correct_for_uniform_samples()
    {
        var samples = Enumerable.Range(0, 5)
            .Select(i => S("render", 1000)).ToArray();

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.Statistics["render"].MeanMs.Should().Be(1000);
        r.Statistics["render"].P50Ms.Should().Be(1000);
        r.Statistics["render"].P95Ms.Should().Be(1000);
        r.Statistics["render"].MaxMs.Should().Be(1000);
        r.Statistics["render"].TotalMs.Should().Be(5000);
    }

    [Fact]
    public void Quantiles_correct_on_known_distribution()
    {
        // Durations 100, 200, 300, ..., 1000 (10 values)
        var samples = Enumerable.Range(1, 10)
            .Select(i => S("render", i * 100)).ToArray();

        var r = PipelineBottleneckDetector.Detect(samples, Now);
        var s = r.Statistics["render"];

        s.SampleCount.Should().Be(10);
        s.MeanMs.Should().Be(550); // (100+...+1000)/10
        // nearest-rank: idx = ceil(q*n)-1
        // q=0.50, n=10 → idx=4 → sorted[4]=500
        // q=0.95, n=10 → idx=9 → sorted[9]=1000
        // q=0.99, n=10 → idx=9 → sorted[9]=1000
        s.P50Ms.Should().Be(500);
        s.P95Ms.Should().Be(1000);
        s.P99Ms.Should().Be(1000);
        s.MaxMs.Should().Be(1000);
        s.TotalMs.Should().Be(5500);
    }

    [Fact]
    public void ShareOfTotal_sums_to_one_across_included_stages()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("a", 100));
        for (var i = 0; i < 5; i++) samples.Add(S("b", 200));
        for (var i = 0; i < 5; i++) samples.Add(S("c", 700));

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        var sum = r.Statistics.Values.Sum(s => s.ShareOfTotal);
        sum.Should().BeApproximately(1.0, 1e-9);
    }

    // ─── Three rankings ────────────────────────────────────────────────

    [Fact]
    public void Mean_ranking_orders_by_mean_desc()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("fast", 100));
        for (var i = 0; i < 5; i++) samples.Add(S("medium", 500));
        for (var i = 0; i < 5; i++) samples.Add(S("slow", 2000));

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.RankedByMean.Select(s => s.Stage)
            .Should().Equal("slow", "medium", "fast");
    }

    [Fact]
    public void P95_ranking_distinguishes_tail_from_mean()
    {
        // Stage "stable": all 500s → mean 500, P95 500
        // Stage "spiky":  4×100 + 1×2000 → mean 480, P95 2000
        // → stable wins MEAN ranking; spiky wins P95 ranking.
        var samples = new List<StageTimingSample>();
        foreach (var v in new long[] { 500, 500, 500, 500, 500 })
            samples.Add(S("stable", v));
        foreach (var v in new long[] { 100, 100, 100, 100, 2000 })
            samples.Add(S("spiky", v));

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.RankedByMean[0].Stage.Should().Be("stable"); // mean wins
        r.RankedByP95[0].Stage.Should().Be("spiky");   // tail wins
    }

    [Fact]
    public void TotalImpact_ranking_can_differ_from_mean_ranking()
    {
        // "rare_heavy": mean 1000, count 5 → total 5000
        // "freq_cheap": mean 200,  count 50 → total 10000
        // freq_cheap should win impact ranking despite lower mean.
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5;  i++) samples.Add(S("rare_heavy", 1000));
        for (var i = 0; i < 50; i++) samples.Add(S("freq_cheap", 200));

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.RankedByMean[0].Stage.Should().Be("rare_heavy");
        r.RankedByTotalImpact[0].Stage.Should().Be("freq_cheap");
    }

    [Fact]
    public void Ranking_tiebreak_is_stage_ordinal_asc()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("zeta", 1000));
        for (var i = 0; i < 5; i++) samples.Add(S("alpha", 1000));
        for (var i = 0; i < 5; i++) samples.Add(S("mike", 1000));

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.RankedByMean.Select(s => s.Stage)
            .Should().Equal("alpha", "mike", "zeta");
    }

    // ─── Identified bottleneck ─────────────────────────────────────────

    [Fact]
    public void Bottleneck_identified_when_top_share_crosses_threshold()
    {
        // render = 80% of total → bottleneck
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("render", 8000));
        for (var i = 0; i < 5; i++) samples.Add(S("upload", 1000));
        for (var i = 0; i < 5; i++) samples.Add(S("voice",  1000));

        var r = PipelineBottleneckDetector.Detect(samples, Now,
            new BottleneckPolicy(BottleneckThresholdShare: 0.30));

        r.IdentifiedBottleneck.Should().Be("render");
        r.Statistics["render"].ShareOfTotal.Should().BeGreaterOrEqualTo(0.30);
    }

    [Fact]
    public void Bottleneck_null_when_no_stage_crosses_threshold()
    {
        // 4 stages each ~25% → no single stage > 30%
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("a", 1000));
        for (var i = 0; i < 5; i++) samples.Add(S("b", 1000));
        for (var i = 0; i < 5; i++) samples.Add(S("c", 1000));
        for (var i = 0; i < 5; i++) samples.Add(S("d", 1000));

        var r = PipelineBottleneckDetector.Detect(samples, Now,
            new BottleneckPolicy(BottleneckThresholdShare: 0.30));

        r.IdentifiedBottleneck.Should().BeNull();
        r.RankedByTotalImpact.Should().HaveCount(4); // all four still listed
    }

    [Fact]
    public void Threshold_zero_always_identifies_top_impact()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("a", 100));
        for (var i = 0; i < 5; i++) samples.Add(S("b", 200));

        var r = PipelineBottleneckDetector.Detect(samples, Now,
            new BottleneckPolicy(BottleneckThresholdShare: 0.0));

        r.IdentifiedBottleneck.Should().Be("b");
    }

    [Fact]
    public void Threshold_one_only_identifies_when_single_stage()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 5; i++) samples.Add(S("only_one", 1000));

        var r = PipelineBottleneckDetector.Detect(samples, Now,
            new BottleneckPolicy(BottleneckThresholdShare: 1.0));

        r.IdentifiedBottleneck.Should().Be("only_one");
    }

    // ─── Min samples gate ──────────────────────────────────────────────

    [Fact]
    public void Stages_below_min_samples_excluded_from_statistics()
    {
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 2; i++) samples.Add(S("under", 9999));   // < 5
        for (var i = 0; i < 5; i++) samples.Add(S("over",  100));

        var r = PipelineBottleneckDetector.Detect(samples, Now,
            new BottleneckPolicy(MinSamplesPerStage: 5));

        r.Statistics.Should().ContainKey("over");
        r.Statistics.Should().NotContainKey("under");
    }

    // ─── Realistic pipeline scenario ───────────────────────────────────

    [Fact]
    public void Realistic_pipeline_render_dominates_total_impact()
    {
        // Full 8-stage pipeline. Render is the heavyweight.
        var samples = new List<StageTimingSample>();
        var rng = new Random(7);
        void Add(string stage, int n, int min, int max)
        {
            for (var i = 0; i < n; i++)
                samples.Add(S(stage, rng.Next(min, max + 1)));
        }
        Add("script_gen",   20, 1500, 3000);
        Add("translation",  20,  500, 1200);
        Add("voice_synth",  20, 2000, 5000);
        Add("scene_gen",    20, 1000, 3000);
        Add("asset_factory",20,  300,  800);
        Add("render",       20, 30000, 90000); // heavyweight
        Add("encoding",     20, 4000, 8000);
        Add("upload",       20, 2000, 5000);

        var r = PipelineBottleneckDetector.Detect(samples, Now);

        r.IdentifiedBottleneck.Should().Be("render");
        r.RankedByMean[0].Stage.Should().Be("render");
        r.RankedByTotalImpact[0].Stage.Should().Be("render");
    }

    // ─── Purity ────────────────────────────────────────────────────────

    [Fact]
    public void Two_runs_with_same_inputs_produce_equal_reports()
    {
        var rng = new Random(42);
        var samples = new List<StageTimingSample>();
        for (var i = 0; i < 100; i++)
        {
            var stage = $"stage_{rng.Next(0, 5)}";
            samples.Add(S(stage, rng.Next(100, 5000), rng.NextDouble() * 20));
        }

        var r1 = PipelineBottleneckDetector.Detect(samples, Now);
        var r2 = PipelineBottleneckDetector.Detect(samples, Now);

        r1.TotalSamples.Should().Be(r2.TotalSamples);
        r1.IdentifiedBottleneck.Should().Be(r2.IdentifiedBottleneck);
        r1.RankedByMean.Select(s => (s.Stage, s.MeanMs))
            .Should().Equal(r2.RankedByMean.Select(s => (s.Stage, s.MeanMs)));
        r1.RankedByP95.Select(s => (s.Stage, s.P95Ms))
            .Should().Equal(r2.RankedByP95.Select(s => (s.Stage, s.P95Ms)));
        r1.RankedByTotalImpact.Select(s => (s.Stage, s.ShareOfTotal))
            .Should().Equal(r2.RankedByTotalImpact.Select(s => (s.Stage, s.ShareOfTotal)));
    }

    // ─── Window boundaries ─────────────────────────────────────────────

    [Fact]
    public void Window_start_and_end_reported()
    {
        var window = TimeSpan.FromHours(6);
        var r = PipelineBottleneckDetector.Detect(
            Array.Empty<StageTimingSample>(), Now,
            new BottleneckPolicy(LookbackWindow: window));

        r.WindowEnd.Should().Be(Now);
        r.WindowStart.Should().Be(Now - window);
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Null_samples_throws()
    {
        var act = () => PipelineBottleneckDetector.Detect(null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Zero_or_negative_LookbackWindow_throws()
    {
        var act = () => PipelineBottleneckDetector.Detect(
            Array.Empty<StageTimingSample>(), Now,
            new BottleneckPolicy(LookbackWindow: TimeSpan.Zero));
        act.Should().Throw<ArgumentOutOfRangeException>();

        var act2 = () => PipelineBottleneckDetector.Detect(
            Array.Empty<StageTimingSample>(), Now,
            new BottleneckPolicy(LookbackWindow: TimeSpan.FromHours(-1)));
        act2.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MinSamplesPerStage_below_one_throws()
    {
        var act = () => PipelineBottleneckDetector.Detect(
            Array.Empty<StageTimingSample>(), Now,
            new BottleneckPolicy(MinSamplesPerStage: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Threshold_outside_unit_interval_throws()
    {
        var actLow = () => PipelineBottleneckDetector.Detect(
            Array.Empty<StageTimingSample>(), Now,
            new BottleneckPolicy(BottleneckThresholdShare: -0.01));
        actLow.Should().Throw<ArgumentOutOfRangeException>();

        var actHigh = () => PipelineBottleneckDetector.Detect(
            Array.Empty<StageTimingSample>(), Now,
            new BottleneckPolicy(BottleneckThresholdShare: 1.01));
        actHigh.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Namespace lint ────────────────────────────────────────────────

    [Fact]
    public void Types_live_in_VideoLab_namespace()
    {
        typeof(PipelineBottleneckDetector).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(StageTimingSample).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(StageStatistics).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(BottleneckReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(BottleneckPolicy).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
