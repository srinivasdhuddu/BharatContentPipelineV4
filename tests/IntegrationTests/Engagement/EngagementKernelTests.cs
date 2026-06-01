// Bharat Cinema OS - Phase E4.1 - Engagement primitive kernel tests.
//
// Pure-static, seed-deterministic. Charter filter excludes nothing
// here; all assertions are unit-deterministic.

namespace IntegrationTests.Engagement;

using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Intelligence.Engagement.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using Xunit;

[Trait("Phase", "ENGAGEMENT-E4.1")]
public sealed class EngagementKernelTests
{
    private static IReadOnlyList<BeatTensor> T7() => new[]
    {
        new BeatTensor(BeatIntent.StandWitness, 0.10, 0.00),
        new BeatTensor(BeatIntent.StandWitness, 0.20, 0.14),
        new BeatTensor(BeatIntent.WalkToward,   0.40, 0.28),
        new BeatTensor(BeatIntent.WalkToward,   0.55, 0.42),
        new BeatTensor(BeatIntent.WalkToward,   0.70, 0.56),
        new BeatTensor(BeatIntent.FightStance,  0.85, 0.70),
        new BeatTensor(BeatIntent.FightStance,  0.95, 0.84),
    };

    private static IReadOnlyList<BeatTensor> T8() => new[]
    {
        new BeatTensor(BeatIntent.StandWitness, 0.10, 0.00),
        new BeatTensor(BeatIntent.StandWitness, 0.20, 0.14),
        new BeatTensor(BeatIntent.WalkToward,   0.40, 0.28),
        new BeatTensor(BeatIntent.WalkToward,   0.55, 0.42),
        new BeatTensor(BeatIntent.WalkToward,   0.70, 0.56),
        new BeatTensor(BeatIntent.FightStance,  0.85, 0.70),
        new BeatTensor(BeatIntent.FightStance,  0.95, 0.84),
        new BeatTensor(BeatIntent.FightStance,  0.99, 0.95),  // T8 extra reward beat
    };

    [Fact]
    public void All_scores_are_in_unit_interval()
    {
        var s = EngagementKernel.ScoreAll(T7(), 99);
        s.AnticipationCurve.Should().BeInRange(0, 1);
        s.RewardDensity.Should().BeInRange(0, 1);
        s.CuriosityGradient.Should().BeInRange(0, 1);
        s.MotionSatisfaction.Should().BeInRange(0, 1);
        s.CognitiveLoad.Should().BeInRange(0, 1);
        s.RhythmLock.Should().BeInRange(0, 1);
    }

    [Fact]
    public void Scores_are_deterministic_across_calls()
    {
        var a = EngagementKernel.ScoreAll(T7(), 99);
        var b = EngagementKernel.ScoreAll(T7(), 99);
        a.Should().Be(b);
        a.ToCanonicalJson().Should().Be(b.ToCanonicalJson());
    }

    [Fact]
    public void Different_seed_yields_different_score()
    {
        var a = EngagementKernel.ScoreAll(T7(), 7);
        var b = EngagementKernel.ScoreAll(T7(), 99);
        a.Should().NotBe(b);
    }

    [Fact]
    public void RewardDensity_T8_greater_than_T7()
    {
        // Claim #8: T8 has an extra high-intensity beat -> reward
        // density strictly higher than T7 at same seed.
        var t7 = EngagementKernel.RewardDensity(T7(), 99);
        var t8 = EngagementKernel.RewardDensity(T8(), 99);
        t8.Should().BeGreaterThan(t7);
    }

    [Fact]
    public void AnticipationCurve_rises_with_monotonic_intensity()
    {
        var monotonic = T7();
        var flat = new[]
        {
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.5),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 1.0),
        };
        EngagementKernel.AnticipationCurve(monotonic, 99)
            .Should().BeGreaterThan(EngagementKernel.AnticipationCurve(flat, 99));
    }

    [Fact]
    public void MotionSatisfaction_favors_fight_over_witness()
    {
        var fightHeavy = new[]
        {
            new BeatTensor(BeatIntent.FightStance, 0.9, 0.0),
            new BeatTensor(BeatIntent.FightStance, 0.9, 0.5),
            new BeatTensor(BeatIntent.FightStance, 0.9, 1.0),
        };
        var witnessHeavy = new[]
        {
            new BeatTensor(BeatIntent.StandWitness, 0.9, 0.0),
            new BeatTensor(BeatIntent.StandWitness, 0.9, 0.5),
            new BeatTensor(BeatIntent.StandWitness, 0.9, 1.0),
        };
        EngagementKernel.MotionSatisfaction(fightHeavy, 99)
            .Should().BeGreaterThan(EngagementKernel.MotionSatisfaction(witnessHeavy, 99));
    }

    [Fact]
    public void CuriosityGradient_grows_with_intent_transitions()
    {
        var transitions = T7();
        var monotone = new[]
        {
            new BeatTensor(BeatIntent.WalkToward, 0.3, 0.0),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.5),
            new BeatTensor(BeatIntent.WalkToward, 0.7, 1.0),
        };
        EngagementKernel.CuriosityGradient(transitions, 99)
            .Should().BeGreaterThan(EngagementKernel.CuriosityGradient(monotone, 99));
    }

    [Fact]
    public void RhythmLock_higher_for_even_spacing()
    {
        var even = T7();
        var uneven = new[]
        {
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.00),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.05),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.10),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.90),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.95),
        };
        EngagementKernel.RhythmLock(even, 99)
            .Should().BeGreaterThan(EngagementKernel.RhythmLock(uneven, 99));
    }

    [Fact]
    public void CognitiveLoad_higher_for_rapid_intensity_swings()
    {
        var calm = new[]
        {
            new BeatTensor(BeatIntent.WalkToward, 0.4, 0.0),
            new BeatTensor(BeatIntent.WalkToward, 0.5, 0.5),
            new BeatTensor(BeatIntent.WalkToward, 0.6, 1.0),
        };
        var chaotic = new[]
        {
            new BeatTensor(BeatIntent.StandWitness, 0.1, 0.0),
            new BeatTensor(BeatIntent.FightStance,  0.9, 0.3),
            new BeatTensor(BeatIntent.StandWitness, 0.1, 0.6),
            new BeatTensor(BeatIntent.FightStance,  0.9, 1.0),
        };
        EngagementKernel.CognitiveLoad(chaotic, 99)
            .Should().BeGreaterThan(EngagementKernel.CognitiveLoad(calm, 99));
    }

    [Fact]
    public void Empty_timeline_yields_zero_scores()
    {
        var empty = System.Array.Empty<BeatTensor>();
        var s = EngagementKernel.ScoreAll(empty, 99);
        s.AnticipationCurve.Should().Be(0.0);
        s.RewardDensity.Should().Be(0.0);
        s.CuriosityGradient.Should().Be(0.0);
        s.MotionSatisfaction.Should().Be(0.0);
        s.CognitiveLoad.Should().Be(0.0);
        s.RhythmLock.Should().Be(0.0);
    }

    [Fact]
    public void Canonical_json_round_trip_is_byte_identical()
    {
        var s = EngagementKernel.ScoreAll(T7(), 42);
        var j1 = s.ToCanonicalJson();
        var j2 = s.ToCanonicalJson();
        j1.Should().Be(j2);
        j1.Should().Contain("\"anticipationCurve\":");
        j1.Should().Contain("\"rewardDensity\":");
        j1.Should().Contain("\"curiosityGradient\":");
        j1.Should().Contain("\"motionSatisfaction\":");
        j1.Should().Contain("\"cognitiveLoad\":");
        j1.Should().Contain("\"rhythmLock\":");
    }
}
