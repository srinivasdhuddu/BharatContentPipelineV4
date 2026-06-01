// Tier-C · Phase C7 — TierCNarrationKit gate.
//
// Reason-trace under test: tierc.narration.kit.<axis>.
//
// Locks the per-story narration-mode invariants (mode, language,
// speakerCount, durationSec±tolerance, persona) for T07/T08/T09.
// Pure CLR, no docker, no FiveTier dep.

using FluentAssertions;
using Xunit;

namespace IntegrationTests.TierC;

public sealed class TierCNarrationCatalogTests
{
    [Fact]
    public void Catalog_HasExactlyThreeKits_InLockPlanOrder()
    {
        TierCNarrationCatalog.All.Should().HaveCount(3);
        TierCNarrationCatalog.All.Select(k => k.Story).Should()
            .Equal(TierCStoryId.T07Mythology, TierCStoryId.T08Kids, TierCStoryId.T09Explainer);
    }

    [Fact]
    public void EveryKit_TargetsThirtySecondReel_WithThreeSecondTolerance()
    {
        foreach (var kit in TierCNarrationCatalog.All)
        {
            kit.ExpectedDurationSec.Should().Be(30,
                $"story={kit.Story} Tier-C reels are 30 s");
            kit.DurationToleranceSec.Should().Be(3,
                $"story={kit.Story} ±3 s tolerance is the lock-plan default");
        }
    }

    [Fact]
    public void T07_IsMythology_Hindi_ThreeVoices_SageNarrator()
    {
        var k = TierCNarrationCatalog.T07Mythology;
        k.Mode.Should().Be(NarrationMode.Mythology);
        k.ExpectedLanguage.Should().Be("hi-IN");
        k.ExpectedSpeakerCount.Should().Be(3);
        k.PromptPersonaTag.Should().Be("sage-narrator");
    }

    [Fact]
    public void T08_IsKids_Hindi_TwoVoices_WarmTeacher()
    {
        var k = TierCNarrationCatalog.T08Kids;
        k.Mode.Should().Be(NarrationMode.Kids);
        k.ExpectedLanguage.Should().Be("hi-IN");
        k.ExpectedSpeakerCount.Should().Be(2);
        k.PromptPersonaTag.Should().Be("warm-teacher");
    }

    [Fact]
    public void T09_IsExplainer_English_OneVoice_NeutralPresenter()
    {
        var k = TierCNarrationCatalog.T09Explainer;
        k.Mode.Should().Be(NarrationMode.Explainer);
        k.ExpectedLanguage.Should().Be("en-IN");
        k.ExpectedSpeakerCount.Should().Be(1);
        k.PromptPersonaTag.Should().Be("neutral-presenter");
    }

    [Fact]
    public void EveryKit_HasUniqueMode_AndUniquePersona()
    {
        TierCNarrationCatalog.All.Select(k => k.Mode).Distinct().Should().HaveCount(3);
        TierCNarrationCatalog.All.Select(k => k.PromptPersonaTag).Distinct().Should().HaveCount(3);
    }

    [Fact]
    public void ForStory_ReturnsMatchingKit_ForEachKnownStory()
    {
        TierCNarrationCatalog.ForStory(TierCStoryId.T07Mythology)
            .Should().BeSameAs(TierCNarrationCatalog.T07Mythology);
        TierCNarrationCatalog.ForStory(TierCStoryId.T08Kids)
            .Should().BeSameAs(TierCNarrationCatalog.T08Kids);
        TierCNarrationCatalog.ForStory(TierCStoryId.T09Explainer)
            .Should().BeSameAs(TierCNarrationCatalog.T09Explainer);
    }

    [Fact]
    public void ForStory_ThrowsArgumentOutOfRange_OnUnknownEnumValue()
    {
        var bogus = (TierCStoryId)999;
        var act = () => TierCNarrationCatalog.ForStory(bogus);
        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithMessage("*tierc.narration.kit.story*");
    }
}

public sealed class TierCNarrationKitValidatorTests
{
    private static NarrationOutcome HappyT09() => new(
        Mode:           NarrationMode.Explainer,
        Language:       "en-IN",
        SpeakerCount:   1,
        DurationSec:    30);

    [Fact]
    public void Validate_HappyPath_ReturnsSatisfied_WithSatisfiedReason()
    {
        var v = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, HappyT09());
        v.IsSatisfied.Should().BeTrue();
        v.Violations.Should().BeEmpty();
        v.Reason.Should().Contain("tierc.narration.kit.satisfied");
        v.Reason.Should().Contain("T09Explainer");
    }

    [Fact]
    public void Validate_DurationWithinTolerance_IsAccepted()
    {
        // 30 ± 3 → 27 and 33 must both pass.
        var lo = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, HappyT09() with { DurationSec = 27 });
        var hi = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, HappyT09() with { DurationSec = 33 });
        lo.IsSatisfied.Should().BeTrue();
        hi.IsSatisfied.Should().BeTrue();
    }

    [Fact]
    public void Validate_DurationOutsideTolerance_FlagsDurationAxis()
    {
        var v = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, HappyT09() with { DurationSec = 26 });
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().ContainSingle(s => s.Contains("tierc.narration.kit.durationSec"));
    }

    [Fact]
    public void Validate_WrongMode_FlagsModeAxis()
    {
        var v = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, HappyT09() with { Mode = NarrationMode.Mythology });
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().ContainSingle(s => s.Contains("tierc.narration.kit.mode"));
    }

    [Fact]
    public void Validate_WrongLanguage_FlagsLanguageAxis()
    {
        var v = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, HappyT09() with { Language = "hi-IN" });
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().ContainSingle(s => s.Contains("tierc.narration.kit.language"));
    }

    [Fact]
    public void Validate_WrongSpeakerCount_FlagsSpeakerCountAxis()
    {
        var v = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, HappyT09() with { SpeakerCount = 2 });
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().ContainSingle(s => s.Contains("tierc.narration.kit.speakerCount"));
    }

    [Fact]
    public void Validate_AllAxesViolated_ReportsAllFourSeparately()
    {
        var bad = new NarrationOutcome(
            Mode:           NarrationMode.Mythology,
            Language:       "hi-IN",
            SpeakerCount:   3,
            DurationSec:    10);
        var v = TierCNarrationKitValidator.Validate(TierCNarrationCatalog.T09Explainer, bad);
        v.IsSatisfied.Should().BeFalse();
        v.Violations.Should().HaveCount(4);
        v.Reason.Should().Contain("violations=4");
    }

    [Fact]
    public void Validate_NullKit_ThrowsFastWithArgumentName()
    {
        var act = () => TierCNarrationKitValidator.Validate(null!, HappyT09());
        act.Should().Throw<ArgumentNullException>().And.ParamName.Should().Be("kit");
    }

    [Fact]
    public void Validate_NullOutcome_ThrowsFastWithArgumentName()
    {
        var act = () => TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T09Explainer, null!);
        act.Should().Throw<ArgumentNullException>().And.ParamName.Should().Be("outcome");
    }

    [Fact]
    public void Validate_T07AndT08_HappyPaths_AreSatisfied()
    {
        var t07 = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T07Mythology,
            new NarrationOutcome(NarrationMode.Mythology, "hi-IN", 3, 30));
        var t08 = TierCNarrationKitValidator.Validate(
            TierCNarrationCatalog.T08Kids,
            new NarrationOutcome(NarrationMode.Kids, "hi-IN", 2, 30));
        t07.IsSatisfied.Should().BeTrue();
        t08.IsSatisfied.Should().BeTrue();
    }
}

/// <summary>
/// Cross-check between the C6 story spec catalog and the C7 narration
/// catalog — every story present in one must be present in the other.
/// Catches future drift.
/// </summary>
public sealed class TierCNarrationKit_StorySpecCrossCheckTests
{
    [Fact]
    public void EveryStorySpec_HasMatchingNarrationKit()
    {
        foreach (var spec in TierCStoryCatalog.All)
        {
            var kit = TierCNarrationCatalog.ForStory(spec.Story);
            kit.Story.Should().Be(spec.Story);
        }
    }

    [Fact]
    public void EveryNarrationKit_HasMatchingStorySpec()
    {
        var specStoryIds = TierCStoryCatalog.All.Select(s => s.Story).ToHashSet();
        foreach (var kit in TierCNarrationCatalog.All)
            specStoryIds.Should().Contain(kit.Story);
    }

    [Fact]
    public void T07_SpeakerCount_MatchesCharacterBlendCount()
    {
        var spec = TierCStoryCatalog.T07Mythology;
        var kit  = TierCNarrationCatalog.T07Mythology;
        kit.ExpectedSpeakerCount.Should().Be(spec.ExpectedCharacterBlends.Count,
            "T07: 3 character blends → 3 voices");
    }

    [Fact]
    public void T08_SpeakerCount_MatchesCharacterBlendCount()
    {
        var spec = TierCStoryCatalog.T08Kids;
        var kit  = TierCNarrationCatalog.T08Kids;
        kit.ExpectedSpeakerCount.Should().Be(spec.ExpectedCharacterBlends.Count,
            "T08: 2 character blends (Narrator + Kid) → 2 voices");
    }

    [Fact]
    public void T09_SpeakerCount_MatchesCharacterBlendCount()
    {
        var spec = TierCStoryCatalog.T09Explainer;
        var kit  = TierCNarrationCatalog.T09Explainer;
        kit.ExpectedSpeakerCount.Should().Be(spec.ExpectedCharacterBlends.Count,
            "T09: 1 character blend (Narrator) → 1 voice");
    }
}
