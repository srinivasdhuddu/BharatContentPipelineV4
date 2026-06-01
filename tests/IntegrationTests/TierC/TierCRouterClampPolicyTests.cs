// Tier-C · Phase C8 — TierCRouterClampPolicy gate.
//
// Reason-trace under test: tierc.router.clamp.<axis>.
//
// Locks the Tier-C router clamp invariants (engine allowlist, Cycles
// cap, whole-video Cycles refusal). Pure CLR, no docker, no FiveTier
// dep. Mirrors lock plan Phase C8 stage 1 and Jira KAN-80.

using FluentAssertions;
using SharedLibrary.Director;
using Xunit;

namespace IntegrationTests.TierC;

public sealed class TierCRouterClampPolicyTests
{
    private static TierCShotAssignment Eevee(int idx)   => new(idx, ShotEngine.Eevee3D);
    private static TierCShotAssignment Cycles(int idx)  => new(idx, ShotEngine.Cinematic3D);

    // ── Constants ──

    [Fact]
    public void Cap_MatchesStorySpecMaxCyclesShotIndices()
    {
        // C6 spec already pins MaxCyclesShotIndices=1. C8 must agree
        // — divergence between the two would let a manifest pass C6
        // while still violating the dispatcher clamp.
        TierCRouterClampPolicy.MaxCyclesShotsPerReel.Should()
            .Be(TierCStoryCatalog.T07Mythology.MaxCyclesShotIndices);
        TierCRouterClampPolicy.MaxCyclesShotsPerReel.Should().Be(1);
    }

    [Fact]
    public void ForbiddenEngines_AreTheNonTierCFamilies()
    {
        TierCRouterClampPolicy.ForbiddenEngines.Should().BeEquivalentTo(new[]
        {
            ShotEngine.Parallax2_5D,
            ShotEngine.Slideshow,
            ShotEngine.TalkingCharacter2D,
            ShotEngine.TalkingCharacter3D,
        });
    }

    // ── Happy paths ──

    [Fact]
    public void Validate_AllEevee3D_IsClamped_WithEmptyCyclesList()
    {
        var v = TierCRouterClampPolicy.Validate(new[]
        {
            Eevee(1), Eevee(2), Eevee(3), Eevee(4),
        });
        v.IsClamped.Should().BeTrue();
        v.CyclesShotIndices.Should().BeEmpty();
        v.Violations.Should().BeEmpty();
        v.Reason.Should().Contain("tierc.router.clamp.clamped");
    }

    [Fact]
    public void Validate_OneCyclesHeroShot_IsClamped()
    {
        var v = TierCRouterClampPolicy.Validate(new[]
        {
            Eevee(1), Cycles(2), Eevee(3),
        });
        v.IsClamped.Should().BeTrue();
        v.CyclesShotIndices.Should().Equal(2);
    }

    [Fact]
    public void Validate_SingleEeveeShot_IsClamped()
    {
        // Edge case: one-shot reel, all-Eevee. Should NOT trigger
        // whole-video-cycles axis (that's a Cycles-only rule).
        var v = TierCRouterClampPolicy.Validate(new[] { Eevee(1) });
        v.IsClamped.Should().BeTrue();
    }

    [Fact]
    public void Validate_SingleCyclesShot_IsHeroOnly_AndClamped()
    {
        // 1-shot 1-Cycles plan is *under* the cap and is not
        // "every shot Cycles + length > 1". It is the legitimate
        // Tier-E hero-shot drop; the clamp must allow it.
        var v = TierCRouterClampPolicy.Validate(new[] { Cycles(1) });
        v.IsClamped.Should().BeTrue();
        v.CyclesShotIndices.Should().Equal(1);
    }

    // ── Cap violation ──

    [Fact]
    public void Validate_TwoCyclesShots_FlagsCyclesCap()
    {
        var v = TierCRouterClampPolicy.Validate(new[]
        {
            Eevee(1), Cycles(2), Cycles(3), Eevee(4),
        });
        v.IsClamped.Should().BeFalse();
        v.CyclesShotIndices.Should().Equal(2, 3);
        v.Violations.Should().ContainSingle(s => s.Contains("tierc.router.clamp.cyclesCap"));
    }

    // ── Whole-video Cycles refusal (the headline C8 rule) ──

    [Fact]
    public void Validate_EveryShotCycles_FlagsWholeVideoAndCap()
    {
        // 3 shots, all Cycles → must trip BOTH the cap (3 > 1) AND
        // the whole-video refusal axis. Distinct tags so dispatcher
        // can log both.
        var v = TierCRouterClampPolicy.Validate(new[]
        {
            Cycles(1), Cycles(2), Cycles(3),
        });
        v.IsClamped.Should().BeFalse();
        v.CyclesShotIndices.Should().Equal(1, 2, 3);
        v.Violations.Should().Contain(s => s.Contains("tierc.router.clamp.cyclesCap"));
        v.Violations.Should().Contain(s => s.Contains("tierc.router.clamp.wholeVideoCycles"));
    }

    // ── Forbidden engines ──

    [Theory]
    [InlineData(ShotEngine.Parallax2_5D)]
    [InlineData(ShotEngine.Slideshow)]
    [InlineData(ShotEngine.TalkingCharacter2D)]
    [InlineData(ShotEngine.TalkingCharacter3D)]
    public void Validate_AnyForbiddenEngine_FlagsEngineAxis(ShotEngine forbidden)
    {
        var v = TierCRouterClampPolicy.Validate(new[]
        {
            Eevee(1), new TierCShotAssignment(2, forbidden), Eevee(3),
        });
        v.IsClamped.Should().BeFalse();
        v.Violations.Should().ContainSingle(s =>
            s.Contains("tierc.router.clamp.engine") && s.Contains(forbidden.ToString()));
    }

    // ── Argument guards ──

    [Fact]
    public void Validate_NullAssignments_ThrowsArgumentNullException()
    {
        var act = () => TierCRouterClampPolicy.Validate(null!);
        act.Should().Throw<ArgumentNullException>().And.ParamName.Should().Be("assignments");
    }

    [Fact]
    public void Validate_EmptyAssignments_ThrowsArgumentException_WithEmptyTag()
    {
        var act = () => TierCRouterClampPolicy.Validate(Array.Empty<TierCShotAssignment>());
        act.Should().Throw<ArgumentException>()
           .WithMessage("*tierc.router.clamp.empty*");
    }

    // ── AssertClamped boundary guard ──

    [Fact]
    public void AssertClamped_HappyPath_DoesNotThrow()
    {
        var act = () => TierCRouterClampPolicy.AssertClamped(new[] { Eevee(1), Eevee(2) });
        act.Should().NotThrow();
    }

    [Fact]
    public void AssertClamped_WholeVideoCycles_ThrowsRouterPolicyViolationException()
    {
        var act = () => TierCRouterClampPolicy.AssertClamped(new[]
        {
            Cycles(1), Cycles(2), Cycles(3),
        });
        act.Should().Throw<RouterPolicyViolationException>()
           .Where(ex => ex.Violations.Count >= 2
                     && ex.Message.Contains("tierc.router.clamp.violated"));
    }

    [Fact]
    public void AssertClamped_TooManyCyclesShots_ThrowsWithEachViolationListed()
    {
        try
        {
            TierCRouterClampPolicy.AssertClamped(new[]
            {
                Eevee(1), Cycles(2), Cycles(3),
            });
            true.Should().BeFalse("AssertClamped must throw");
        }
        catch (RouterPolicyViolationException ex)
        {
            ex.Violations.Should().ContainSingle(s => s.Contains("cyclesCap"));
        }
    }
}

/// <summary>
/// Cross-check: the clamp policy must agree with every story spec
/// in the C6 catalog. If a future story raises its
/// <see cref="TierCStorySpec.MaxCyclesShotIndices"/> above the policy
/// cap, the clamp would silently allow more Cycles than C6 promises.
/// </summary>
public sealed class TierCRouterClamp_StorySpecCrossCheckTests
{
    [Fact]
    public void EveryStorySpec_AgreesWithRouterClampCap()
    {
        foreach (var spec in TierCStoryCatalog.All)
        {
            spec.MaxCyclesShotIndices.Should()
                .BeLessThanOrEqualTo(TierCRouterClampPolicy.MaxCyclesShotsPerReel,
                    $"story={spec.Story} cyclesMax must not exceed router clamp");
        }
    }

    [Fact]
    public void EveryStorySpec_PinsExactlyOneCyclesAllowance()
    {
        // Today every Tier-C story is at the cap. If a future story
        // drops below, that's fine; if it goes above, the previous
        // test fails. This test pins the *current* invariant.
        foreach (var spec in TierCStoryCatalog.All)
            spec.MaxCyclesShotIndices.Should().Be(1,
                $"story={spec.Story} current Tier-C invariant: ≤1 hero Cycles shot");
    }
}
