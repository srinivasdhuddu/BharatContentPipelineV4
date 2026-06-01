// Bharat Cinema OS - Phase E4.2 - Policy pack kernel tests.

namespace IntegrationTests.Engagement;

using FluentAssertions;
using SharedLibrary.Intelligence.Engagement.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using Xunit;

[Trait("Phase", "POLICY-E4.2")]
public sealed class PolicyKernelTests
{
    [Fact]
    public void All_three_packs_sum_to_one()
    {
        foreach (var p in new[] { PolicyPacks.Kids, PolicyPacks.Devotional, PolicyPacks.Adult })
        {
            double sum = p.WAnticipation + p.WReward + p.WCuriosity
                       + p.WMotion + p.WCognitiveLoadPenalty + p.WRhythm;
            sum.Should().BeApproximately(1.0, 1e-9);
        }
    }

    [Fact]
    public void Pack_selection_deterministic()
    {
        PolicyPacks.For(AudiencePack.Kids).Should().Be(PolicyPacks.Kids);
        PolicyPacks.For(AudiencePack.Devotional).Should().Be(PolicyPacks.Devotional);
        PolicyPacks.For(AudiencePack.Adult).Should().Be(PolicyPacks.Adult);
    }

    [Fact]
    public void GenerateTimeline_is_deterministic()
    {
        var a = PolicyKernel.GenerateTimeline(PolicyPacks.Kids, 16, 7);
        var b = PolicyKernel.GenerateTimeline(PolicyPacks.Kids, 16, 7);
        a.Count.Should().Be(b.Count);
        for (int i = 0; i < a.Count; i++) a[i].Should().Be(b[i]);
    }

    [Fact]
    public void GenerateTimeline_different_seeds_differ()
    {
        var a = PolicyKernel.GenerateTimeline(PolicyPacks.Kids, 16, 7);
        var b = PolicyKernel.GenerateTimeline(PolicyPacks.Kids, 16, 8);
        bool anyDiff = false;
        for (int i = 0; i < a.Count; i++) if (!a[i].Equals(b[i])) { anyDiff = true; break; }
        anyDiff.Should().BeTrue();
    }

    [Fact]
    public void Kids_pack_scores_higher_on_chaotic_action_timeline()
    {
        var actionTl = ChaoticActionTimeline();
        var calmTl   = CalmDevotionalTimeline();
        var aScore = PolicyKernel.WeightedScore(PolicyPacks.Kids, actionTl, 99);
        var cScore = PolicyKernel.WeightedScore(PolicyPacks.Kids, calmTl,   99);
        aScore.Should().BeGreaterThan(cScore);
    }

    [Fact]
    public void Devotional_pack_scores_higher_on_calm_anticipation_timeline()
    {
        var actionTl = ChaoticActionTimeline();
        var calmTl   = CalmDevotionalTimeline();
        var aScore = PolicyKernel.WeightedScore(PolicyPacks.Devotional, actionTl, 99);
        var cScore = PolicyKernel.WeightedScore(PolicyPacks.Devotional, calmTl,   99);
        cScore.Should().BeGreaterThan(aScore);
    }

    // Chaotic action: many fights, rapid intensity swings, frequent
    // intent flips => high motion, high cognitive load, high reward.
    private static IReadOnlyList<BeatTensor> ChaoticActionTimeline() => new[]
    {
        new BeatTensor(BeatIntent.FightStance, 0.95, 0.00),
        new BeatTensor(BeatIntent.WalkToward,  0.30, 0.07),
        new BeatTensor(BeatIntent.FightStance, 0.98, 0.14),
        new BeatTensor(BeatIntent.StandWitness,0.20, 0.21),
        new BeatTensor(BeatIntent.FightStance, 0.90, 0.28),
        new BeatTensor(BeatIntent.WalkToward,  0.35, 0.35),
        new BeatTensor(BeatIntent.FightStance, 0.95, 0.42),
        new BeatTensor(BeatIntent.StandWitness,0.25, 0.49),
        new BeatTensor(BeatIntent.FightStance, 0.99, 0.56),
        new BeatTensor(BeatIntent.WalkToward,  0.30, 0.63),
        new BeatTensor(BeatIntent.FightStance, 0.97, 0.70),
        new BeatTensor(BeatIntent.StandWitness,0.20, 0.77),
        new BeatTensor(BeatIntent.FightStance, 0.92, 0.84),
        new BeatTensor(BeatIntent.WalkToward,  0.40, 0.91),
        new BeatTensor(BeatIntent.FightStance, 0.99, 0.98),
    };

    // Calm devotional: long stillness, gentle rise, single transition
    // late, even spacing => high anticipation, high rhythm, low load.
    private static IReadOnlyList<BeatTensor> CalmDevotionalTimeline() => new[]
    {
        new BeatTensor(BeatIntent.StandWitness, 0.20, 0.00),
        new BeatTensor(BeatIntent.StandWitness, 0.25, 0.07),
        new BeatTensor(BeatIntent.StandWitness, 0.30, 0.14),
        new BeatTensor(BeatIntent.StandWitness, 0.35, 0.21),
        new BeatTensor(BeatIntent.StandWitness, 0.40, 0.28),
        new BeatTensor(BeatIntent.StandWitness, 0.45, 0.35),
        new BeatTensor(BeatIntent.StandWitness, 0.50, 0.42),
        new BeatTensor(BeatIntent.StandWitness, 0.55, 0.49),
        new BeatTensor(BeatIntent.WalkToward,   0.60, 0.56),
        new BeatTensor(BeatIntent.WalkToward,   0.65, 0.63),
        new BeatTensor(BeatIntent.WalkToward,   0.70, 0.70),
        new BeatTensor(BeatIntent.WalkToward,   0.75, 0.77),
        new BeatTensor(BeatIntent.WalkToward,   0.80, 0.84),
        new BeatTensor(BeatIntent.WalkToward,   0.85, 0.91),
        new BeatTensor(BeatIntent.WalkToward,   0.90, 0.98),
    };

    [Fact]
    public void Weighted_score_in_unit_interval()
    {
        var tl = PolicyKernel.GenerateTimeline(PolicyPacks.Adult, 16, 99);
        foreach (var p in new[] { PolicyPacks.Kids, PolicyPacks.Devotional, PolicyPacks.Adult })
            PolicyKernel.WeightedScore(p, tl, 99).Should().BeInRange(0, 1);
    }

    [Fact]
    public void Empty_timeline_yields_zero_weighted_score_or_neutral()
    {
        var empty = System.Array.Empty<BeatTensor>();
        var v = PolicyKernel.WeightedScore(PolicyPacks.Kids, empty, 99);
        v.Should().BeInRange(0, 1);
    }

    [Fact]
    public void Pack_canonical_json_round_trip_byte_identical()
    {
        var j1 = PolicyPacks.Kids.ToCanonicalJson();
        var j2 = PolicyPacks.Kids.ToCanonicalJson();
        j1.Should().Be(j2);
        j1.Should().Contain("\"pack\":\"Kids\"");
        PolicyPacks.Kids.Ns.Should().Be("rcos.policy.kids");
        PolicyPacks.Devotional.Ns.Should().Be("rcos.policy.devotional");
        PolicyPacks.Adult.Ns.Should().Be("rcos.policy.adult");
    }

    [Fact]
    public void Kids_timeline_has_no_StandWitness_late()
    {
        var tl = PolicyKernel.GenerateTimeline(PolicyPacks.Kids, 16, 99);
        for (int i = 0; i < tl.Count; i++)
        {
            if (tl[i].Phase > 0.5)
                tl[i].Intent.Should().NotBe(BeatIntent.StandWitness,
                    "kids pack avoids StandWitness in the latter half");
        }
    }

    [Fact]
    public void Adult_timeline_contains_all_three_intents()
    {
        var tl = PolicyKernel.GenerateTimeline(PolicyPacks.Adult, 12, 99);
        bool hasStand = false, hasWalk = false, hasFight = false;
        foreach (var b in tl)
        {
            if (b.Intent == BeatIntent.StandWitness) hasStand = true;
            if (b.Intent == BeatIntent.WalkToward) hasWalk = true;
            if (b.Intent == BeatIntent.FightStance) hasFight = true;
        }
        (hasStand && hasWalk && hasFight).Should().BeTrue();
    }
}
