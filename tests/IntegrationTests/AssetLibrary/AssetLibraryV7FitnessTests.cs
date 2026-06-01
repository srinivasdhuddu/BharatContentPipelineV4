// AL7 — Asset Library v2 · Story-Fitness Learning gate suite.
//
// Pure deterministic — no clock, no PRNG.  100-event synthetic
// fixture asserts EWMA convergence + reason-trace + boost behaviour.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Fitness;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public sealed class AssetLibraryV7FitnessTests
{
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AssetA = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AssetB = new("22222222-2222-2222-2222-222222222222");

    private sealed class InMemLog : IAssetUsageEventLog
    {
        private readonly List<AssetUsageEvent> _xs = new();
        public void Write(AssetUsageEvent ev) => _xs.Add(ev);
        public IReadOnlyList<AssetUsageEvent> All() => _xs;
    }

    private static AssetUsageEvent E(Guid id, double q, int seq, string story = "krishna_arjuna", string nat = "hi-IN", string mood = "warrior")
        => new(id, story, nat, mood, q, FixedUtc.AddSeconds(seq));

    private static AssetCandidate Cand(Guid id, string name = "krishna") =>
        new(
            AssetId: id,
            Kind: AssetKind3D.Rig,
            Name: name,
            Bcp47: "hi-IN",
            NativityFamilyPath: NativityFamilyTree.PathOf("hi-IN"),
            CulturalCues: ImmutableArray<string>.Empty,
            Revision: 1,
            StyleHash: "default",
            RelativePath: $"rig/x/{name}/v1/{name}.bin");

    // ─────────── Writer ───────────

    [Fact] public void Writer_Ns_Is_Reason_Traced() => StoryFitnessWriter.Ns.Should().Be("asset.fitness.event");

    [Fact]
    public void Writer_Records_Event_In_Append_Order()
    {
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 0.5, 1));
        StoryFitnessWriter.Record(log, E(AssetB, 0.7, 2));
        log.All().Should().HaveCount(2);
        log.All()[0].AssetId.Should().Be(AssetA);
        log.All()[1].AssetId.Should().Be(AssetB);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public void Writer_Rejects_Out_Of_Range_Quality(double q)
    {
        var log = new InMemLog();
        ((Action)(() => StoryFitnessWriter.Record(log, E(AssetA, q, 1))))
            .Should().Throw<ArgumentException>().WithMessage("*ObservedQuality*");
    }

    [Fact]
    public void Writer_Rejects_Empty_Keys()
    {
        var log = new InMemLog();
        ((Action)(() => StoryFitnessWriter.Record(log, E(AssetA, 0.5, 1, story: "")))).Should().Throw<ArgumentException>();
        ((Action)(() => StoryFitnessWriter.Record(log, E(AssetA, 0.5, 1, nat: "")))).Should().Throw<ArgumentException>();
        ((Action)(() => StoryFitnessWriter.Record(log, E(AssetA, 0.5, 1, mood: "")))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Writer_Null_Args_Throw()
    {
        var log = new InMemLog();
        ((Action)(() => StoryFitnessWriter.Record(null!, E(AssetA, 0.5, 1)))).Should().Throw<ArgumentNullException>();
        ((Action)(() => StoryFitnessWriter.Record(log, null!))).Should().Throw<ArgumentNullException>();
    }

    // ─────────── Aggregator ───────────

    [Fact] public void Aggregator_Ns_Is_Reason_Traced() => StoryFitnessAggregator.Ns.Should().Be("asset.fitness.agg");

    [Fact]
    public void Aggregator_Empty_Log_Returns_Empty_Snapshot()
    {
        var snap = StoryFitnessAggregator.Fold(new InMemLog());
        snap.Entries.Should().BeEmpty();
        snap.TotalEvents.Should().Be(0);
        snap.Alpha.Should().Be(StoryFitnessAggregator.DefaultAlpha);
        snap.Reason.Should().Contain("asset.fitness.agg").And.Contain("0 events");
    }

    [Fact]
    public void Aggregator_Single_Event_Initialises_To_That_Quality()
    {
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 0.42, 1));
        var snap = StoryFitnessAggregator.Fold(log);
        var entry = snap.Entries.Single();
        entry.Value.Fitness.Should().BeApproximately(0.42, 1e-12);
        entry.Value.SampleCount.Should().Be(1);
    }

    [Fact]
    public void Aggregator_Ewma_Math_Matches_Closed_Form()
    {
        // Sequence: 1.0 then 0.0 → α=0.2 → f1=1.0, f2=0.8 → 0.8.
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 1.0, 1));
        StoryFitnessWriter.Record(log, E(AssetA, 0.0, 2));
        var snap = StoryFitnessAggregator.Fold(log, alpha: 0.2);
        snap.Entries.Single().Value.Fitness.Should().BeApproximately(0.8, 1e-12);
        snap.Entries.Single().Value.SampleCount.Should().Be(2);
    }

    [Fact]
    public void Aggregator_Determinism_100_Event_Replay()
    {
        // Build a deterministic 100-event stream split between two keys.
        var log1 = new InMemLog();
        var log2 = new InMemLog();
        for (int i = 0; i < 100; i++)
        {
            // alternating quality 0.9, 0.1 for AssetA on warrior/hi-IN; AssetB on tender/hi-IN.
            var q = (i % 2 == 0) ? 0.9 : 0.1;
            var ev = (i < 50)
                ? E(AssetA, q, i)
                : E(AssetB, q, i, mood: "tender");
            StoryFitnessWriter.Record(log1, ev);
            StoryFitnessWriter.Record(log2, ev);
        }

        var s1 = StoryFitnessAggregator.Fold(log1);
        var s2 = StoryFitnessAggregator.Fold(log2);
        s1.TotalEvents.Should().Be(100);
        s1.Entries.Should().HaveCount(2);
        foreach (var k in s1.Entries.Keys)
            s2.Entries[k].Should().Be(s1.Entries[k]);
    }

    [Fact]
    public void Aggregator_Different_Keys_Stay_Separate()
    {
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 1.0, 1, mood: "warrior"));
        StoryFitnessWriter.Record(log, E(AssetA, 0.0, 2, mood: "tender"));
        var snap = StoryFitnessAggregator.Fold(log);
        snap.Entries.Should().HaveCount(2);
        snap.Entries[new FitnessKey(AssetA, "krishna_arjuna", "hi-IN", "warrior")].Fitness.Should().Be(1.0);
        snap.Entries[new FitnessKey(AssetA, "krishna_arjuna", "hi-IN", "tender")].Fitness.Should().Be(0.0);
    }

    [Fact]
    public void Aggregator_Convergence_Toward_Steady_Quality()
    {
        var log = new InMemLog();
        for (int i = 0; i < 100; i++) StoryFitnessWriter.Record(log, E(AssetA, 0.85, i));
        var snap = StoryFitnessAggregator.Fold(log);
        // After 100 iterations of constant input, EWMA has converged to within float64 epsilon.
        snap.Entries.Single().Value.Fitness.Should().BeApproximately(0.85, 1e-9);
        snap.Entries.Single().Value.SampleCount.Should().Be(100);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Aggregator_Rejects_Bad_Alpha(double a)
    {
        ((Action)(() => StoryFitnessAggregator.Fold(new InMemLog(), a)))
            .Should().Throw<ArgumentException>().WithMessage("*alpha*");
    }

    [Fact]
    public void Aggregator_Null_Log_Throws()
    {
        ((Action)(() => StoryFitnessAggregator.Fold(null!))).Should().Throw<ArgumentNullException>();
    }

    // ─────────── Boost ───────────

    [Fact] public void Boost_Ns_Is_Reason_Traced() => StoryFitnessBoost.Ns.Should().Be("asset.fitness.boost");

    [Fact]
    public void Boost_GenerationRequired_PassThrough()
    {
        var snap = StoryFitnessAggregator.Fold(new InMemLog());
        var prior = new AssetSearchVerdict.GenerationRequired(
            new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty),
            "search: gen required");
        var after = StoryFitnessBoost.Promote(prior, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Should().BeSameAs(prior);
    }

    [Fact]
    public void Boost_HardBlocked_PassThrough()
    {
        var snap = StoryFitnessAggregator.Fold(new InMemLog());
        var prior = new AssetSearchVerdict.HardBlocked(
            ImmutableArray.Create(AssetA), "search: hard blocked");
        var after = StoryFitnessBoost.Promote(prior, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Should().BeSameAs(prior);
    }

    [Fact]
    public void Boost_Hit_With_No_Fitness_Data_Reason_Says_PassThrough()
    {
        var snap = StoryFitnessAggregator.Fold(new InMemLog());
        var hit = new AssetSearchVerdict.Hit(Cand(AssetA), 70, "search: hit");
        var after = StoryFitnessBoost.Promote(hit, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Should().BeOfType<AssetSearchVerdict.Hit>();
        ((AssetSearchVerdict.Hit)after).Score.Should().Be(70);
        after.Reason.Should().Contain("no fitness data");
    }

    [Fact]
    public void Boost_Hit_With_Perfect_Fitness_Adds_MaxBoost_Clamped_At_100()
    {
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 1.0, 1));
        var snap = StoryFitnessAggregator.Fold(log);
        var hit = new AssetSearchVerdict.Hit(Cand(AssetA), 90, "search: hit");
        var after = (AssetSearchVerdict.Hit)StoryFitnessBoost.Promote(hit, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Score.Should().Be(100); // clamp 90 + 20 = 110 → 100
        after.Reason.Should().Contain("asset.fitness.boost").And.Contain("+20");
    }

    [Fact]
    public void Boost_DegradedHit_InLeaf_Promotes_To_Hit_When_Above_Threshold()
    {
        // fitness=1.0 → +20 boost.  prior degraded score 50 + 20 = 70 ≥ 60 → Hit.
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 1.0, 1));
        var snap = StoryFitnessAggregator.Fold(log);
        var deg = new AssetSearchVerdict.DegradedHit(Cand(AssetA), 50, AscendDistance: 0, Reason: "search: degraded");
        var after = StoryFitnessBoost.Promote(deg, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Should().BeOfType<AssetSearchVerdict.Hit>();
        ((AssetSearchVerdict.Hit)after).Score.Should().Be(70);
        after.Reason.Should().Contain("promoted DegradedHit→Hit");
    }

    [Fact]
    public void Boost_DegradedHit_InLeaf_Stays_Degraded_When_Below_Threshold()
    {
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 0.1, 1)); // 0.1*20=2 boost
        var snap = StoryFitnessAggregator.Fold(log);
        var deg = new AssetSearchVerdict.DegradedHit(Cand(AssetA), 50, AscendDistance: 0, Reason: "search: degraded");
        var after = StoryFitnessBoost.Promote(deg, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Should().BeOfType<AssetSearchVerdict.DegradedHit>();
        ((AssetSearchVerdict.DegradedHit)after).Score.Should().Be(52);
    }

    [Fact]
    public void Boost_DegradedHit_CrossLeaf_Never_AutoPromotes()
    {
        // Even with fitness=1.0, ascend>0 must NOT promote to Hit (no silent fallback).
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 1.0, 1));
        var snap = StoryFitnessAggregator.Fold(log);
        var deg = new AssetSearchVerdict.DegradedHit(Cand(AssetA), 50, AscendDistance: 2, Reason: "search: family-climb");
        var after = StoryFitnessBoost.Promote(deg, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Should().BeOfType<AssetSearchVerdict.DegradedHit>();
        var d2 = (AssetSearchVerdict.DegradedHit)after;
        d2.Score.Should().Be(70); // boosted
        d2.AscendDistance.Should().Be(2); // preserved
    }

    [Fact]
    public void Boost_Different_Story_Or_Mood_Misses_Lookup()
    {
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 1.0, 1, mood: "warrior"));
        var snap = StoryFitnessAggregator.Fold(log);
        var hit = new AssetSearchVerdict.Hit(Cand(AssetA), 70, "search: hit");
        // Different mood → no fitness for this key → score unchanged.
        var after = (AssetSearchVerdict.Hit)StoryFitnessBoost.Promote(hit, snap, "krishna_arjuna", "hi-IN", "tender");
        after.Score.Should().Be(70);
        after.Reason.Should().Contain("no fitness data");
    }

    [Fact]
    public void Boost_Reason_Echoes_All_Required_Tokens()
    {
        var log = new InMemLog();
        StoryFitnessWriter.Record(log, E(AssetA, 0.5, 1));
        var snap = StoryFitnessAggregator.Fold(log);
        var hit = new AssetSearchVerdict.Hit(Cand(AssetA), 70, "search: hit");
        var after = StoryFitnessBoost.Promote(hit, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Reason.Should().Contain("asset.fitness.boost");
        after.Reason.Should().MatchRegex(@"fitness=\d+\.\d{1,3}");
        after.Reason.Should().Contain("n=1");
    }

    [Fact]
    public void Boost_Null_Args_Throw()
    {
        var snap = StoryFitnessAggregator.Fold(new InMemLog());
        var hit = new AssetSearchVerdict.Hit(Cand(AssetA), 70, "search: hit");
        ((Action)(() => StoryFitnessBoost.Promote(null!, snap, "s", "n", "m"))).Should().Throw<ArgumentNullException>();
        ((Action)(() => StoryFitnessBoost.Promote(hit, null!, "s", "n", "m"))).Should().Throw<ArgumentNullException>();
        ((Action)(() => StoryFitnessBoost.Promote(hit, snap, "", "n", "m"))).Should().Throw<ArgumentException>();
        ((Action)(() => StoryFitnessBoost.Promote(hit, snap, "s", "", "m"))).Should().Throw<ArgumentException>();
        ((Action)(() => StoryFitnessBoost.Promote(hit, snap, "s", "n", ""))).Should().Throw<ArgumentException>();
    }

    // ─────────── End-to-end: writer → aggregator → boost ───────────

    [Fact]
    public void EndToEnd_100_Render_Fixture_Boost_Converges_Deterministically()
    {
        // 100 renders all with quality 0.85 for AssetA on (krishna_arjuna, hi-IN, warrior).
        // Expected EWMA → 0.85 → boost = round(17.0) = 17.
        var log = new InMemLog();
        for (int i = 0; i < 100; i++) StoryFitnessWriter.Record(log, E(AssetA, 0.85, i));
        var snap = StoryFitnessAggregator.Fold(log);

        var hit = new AssetSearchVerdict.Hit(Cand(AssetA), 60, "search: hit");
        var after = (AssetSearchVerdict.Hit)StoryFitnessBoost.Promote(hit, snap, "krishna_arjuna", "hi-IN", "warrior");
        after.Score.Should().Be(77); // 60 + 17
        after.Reason.Should().Contain("+17");

        // Replay must be byte-equal.
        var snap2 = StoryFitnessAggregator.Fold(log);
        var after2 = (AssetSearchVerdict.Hit)StoryFitnessBoost.Promote(hit, snap2, "krishna_arjuna", "hi-IN", "warrior");
        after2.Score.Should().Be(after.Score);
        after2.Reason.Should().Be(after.Reason);
    }
}
