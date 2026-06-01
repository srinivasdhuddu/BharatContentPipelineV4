// VL.cog.intent — functional facts for RenderIntentResolver.
//
// Locks the user-facing choice surface: friendly intent → SceneRenderPlan,
// pure deterministic projection. Each test row pins one cell of the locked
// intent → mode table.

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class RenderIntentResolverTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static SceneHint H(int n,
        bool hero = false, bool battle = false, bool verse = false, bool dialogue = false) =>
        new(n, hero, battle, verse, dialogue);

    // ─── Uniform intents (no hint sensitivity) ──────────────────────────

    [Theory]
    [InlineData(UserRenderIntent.SlideshowFast,  RenderMode.Slideshow)]
    [InlineData(UserRenderIntent.Parallax2_5D,  RenderMode.Parallax2_5D)]
    [InlineData(UserRenderIntent.Premium3D,      RenderMode.BlenderAutoDirected)]
    [InlineData(UserRenderIntent.NewsExplainer,  RenderMode.Slideshow)]
    public void Resolve_UniformIntent_AllScenesGetSameMode(UserRenderIntent intent, RenderMode expected)
    {
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), intent, sceneCount: 4, T0);

        plan.Decisions.Should().HaveCount(4);
        plan.Decisions.Should().OnlyContain(d => d.ChosenMode == expected);
        plan.Decisions.Should().OnlyContain(d => d.Confidence == 1.0f);
        plan.Dominant.Should().Be(expected);
    }

    // ─── HybridCinematic ────────────────────────────────────────────────

    [Fact]
    public void Resolve_HybridCinematic_HeroBecomesBlender_RestStays2_5D()
    {
        var hints = new[] { H(1), H(2, hero: true), H(3) };
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.HybridCinematic, hints, T0);

        plan.Decisions.Single(d => d.SceneNumber == 1).ChosenMode.Should().Be(RenderMode.Parallax2_5D);
        plan.Decisions.Single(d => d.SceneNumber == 2).ChosenMode.Should().Be(RenderMode.BlenderAutoDirected);
        plan.Decisions.Single(d => d.SceneNumber == 3).ChosenMode.Should().Be(RenderMode.Parallax2_5D);
    }

    [Fact]
    public void Resolve_HybridCinematic_HeroSceneRationaleTaggedHero()
    {
        var hints = new[] { H(1, hero: true) };
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.HybridCinematic, hints, T0);
        plan.Decisions[0].Rationale.Single().Should().Be("user-intent:HybridCinematic:hero");
    }

    // ─── KidsAnimated ───────────────────────────────────────────────────

    [Fact]
    public void Resolve_KidsAnimated_HeroBlender_RestCharacterAnimated()
    {
        var hints = new[] { H(1), H(2, hero: true) };
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.KidsAnimated, hints, T0);

        plan.Decisions.Single(d => d.SceneNumber == 1).ChosenMode.Should().Be(RenderMode.CharacterAnimated);
        plan.Decisions.Single(d => d.SceneNumber == 2).ChosenMode.Should().Be(RenderMode.BlenderAutoDirected);
    }

    // ─── SpiritualCalm ──────────────────────────────────────────────────

    [Fact]
    public void Resolve_SpiritualCalm_VerseToSlideshow_HeroAnd2_5D()
    {
        var hints = new[] { H(1, verse: true), H(2, hero: true), H(3) };
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.SpiritualCalm, hints, T0);

        plan.Decisions.Single(d => d.SceneNumber == 1).ChosenMode.Should().Be(RenderMode.Slideshow);
        plan.Decisions.Single(d => d.SceneNumber == 2).ChosenMode.Should().Be(RenderMode.Parallax2_5D);
        plan.Decisions.Single(d => d.SceneNumber == 3).ChosenMode.Should().Be(RenderMode.Parallax2_5D);
        plan.Decisions.Single(d => d.SceneNumber == 1).Rationale.Single()
            .Should().Be("user-intent:SpiritualCalm:verse");
    }

    [Fact]
    public void Resolve_SpiritualCalm_VerseTakesPrecedenceOverHero()
    {
        // A hero-tagged AND verse-tagged scene falls to Slideshow (verse rule
        // is checked first). Locked precedence — kept stable for replay.
        var hints = new[] { H(1, hero: true, verse: true) };
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.SpiritualCalm, hints, T0);
        plan.Decisions[0].ChosenMode.Should().Be(RenderMode.Slideshow);
    }

    // ─── MythologicalEpic ───────────────────────────────────────────────

    [Fact]
    public void Resolve_MythologicalEpic_BattleToBlenderParametric_DialogueTo2_5D()
    {
        var hints = new[] { H(1, dialogue: true), H(2, battle: true), H(3) };
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.MythologicalEpic, hints, T0);

        plan.Decisions.Single(d => d.SceneNumber == 1).ChosenMode.Should().Be(RenderMode.Parallax2_5D);
        plan.Decisions.Single(d => d.SceneNumber == 2).ChosenMode.Should().Be(RenderMode.BlenderParametric);
        plan.Decisions.Single(d => d.SceneNumber == 3).ChosenMode.Should().Be(RenderMode.Parallax2_5D);
        plan.Decisions.Single(d => d.SceneNumber == 2).Rationale.Single()
            .Should().Be("user-intent:MythologicalEpic:battle");
    }

    // ─── Determinism + ordering ─────────────────────────────────────────

    [Fact]
    public void Resolve_DecisionsAreOrderedBySceneNumber_RegardlessOfHintOrder()
    {
        var hints = new[] { H(3), H(1), H(2) };
        var plan = RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.Parallax2_5D, hints, T0);
        plan.Decisions.Select(d => d.SceneNumber).Should().Equal(new[] { 1, 2, 3 });
    }

    [Fact]
    public void Resolve_RepeatedCalls_ProduceIdenticalDecisions()
    {
        var jobId = Guid.NewGuid();
        var hints = new[] { H(1), H(2, hero: true), H(3, battle: true) };
        var a = RenderIntentResolver.Resolve(jobId, UserRenderIntent.MythologicalEpic, hints, T0);
        var b = RenderIntentResolver.Resolve(jobId, UserRenderIntent.MythologicalEpic, hints, T0);

        a.Decisions.Select(d => (d.SceneNumber, d.ChosenMode, d.Rationale.Single()))
            .Should().Equal(b.Decisions.Select(d => (d.SceneNumber, d.ChosenMode, d.Rationale.Single())));
    }

    // ─── Defensive ──────────────────────────────────────────────────────

    [Fact]
    public void Resolve_AutoIntent_Throws()
    {
        FluentActions.Invoking(() =>
                RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.Auto, sceneCount: 1, T0))
            .Should().Throw<ArgumentException>()
            .WithMessage("*Auto*");
    }

    [Fact]
    public void Resolve_EmptyHints_Throws()
    {
        FluentActions.Invoking(() =>
                RenderIntentResolver.Resolve(Guid.NewGuid(),
                    UserRenderIntent.Parallax2_5D, Array.Empty<SceneHint>(), T0))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Resolve_DuplicateSceneNumbers_Throws()
    {
        var hints = new[] { H(1), H(1) };
        FluentActions.Invoking(() =>
                RenderIntentResolver.Resolve(Guid.NewGuid(), UserRenderIntent.Parallax2_5D, hints, T0))
            .Should().Throw<ArgumentException>()
            .WithMessage("*Duplicate SceneNumber*");
    }

    [Fact]
    public void Resolve_NonPositiveSceneCount_Throws()
    {
        FluentActions.Invoking(() =>
                RenderIntentResolver.Resolve(Guid.NewGuid(),
                    UserRenderIntent.Parallax2_5D, sceneCount: 0, T0))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Composition: feeds JobCognitiveOrchestrator ────────────────────

    [Fact]
    public void Resolve_FeedsJobCognitiveOrchestrator_EndToEnd()
    {
        // Capstone: pick "Spiritual Calm", resolve to plan, run cognitive
        // plane, verify routing/asset plan match the intent's mode mix.
        var hints = new[]
        {
            H(1),                  // narrative → Parallax2_5D
            H(2, verse: true),     // verse → Slideshow
            H(3, hero: true),      // hero → Parallax2_5D
        };
        var plan = RenderIntentResolver.Resolve(
            Guid.NewGuid(), UserRenderIntent.SpiritualCalm, hints, T0);

        var caps = new[]
        {
            new RenderEngineCapability("ffmpeg",    new[] { RenderMode.Parallax2_5D }, false, 32, 0, true, 0),
            new RenderEngineCapability("shotstack", new[] { RenderMode.Slideshow },     false, 32, 0, true, 0),
        };
        var intents = new[]
        {
            new SceneAssetIntent(1, new[] { "priest" }, Array.Empty<string>(), "temple",  NeedsVoice: true,  NeedsBgm: false),
            new SceneAssetIntent(2, Array.Empty<string>(), Array.Empty<string>(), "scroll", NeedsVoice: false, NeedsBgm: true),
            new SceneAssetIntent(3, new[] { "priest" }, Array.Empty<string>(), "temple",  NeedsVoice: true,  NeedsBgm: false),
        };
        AssetCandidatePool perfect = _ => new[] { new AssetCandidate("a", 0.95, 0.90, false) };

        var result = JobCognitiveOrchestrator.Run(new JobCognitiveRequest(
            JobId: Guid.NewGuid(),
            ScriptHash: "h",
            ModePlan: plan,
            Capabilities: caps,
            SceneIntents: intents,
            CandidatePool: perfect));

        result.IsReadyToRender.Should().BeTrue();
        result.Routing.Assignments.Single(a => a.SceneNumber == 1).EngineId.Should().Be("ffmpeg");
        result.Routing.Assignments.Single(a => a.SceneNumber == 2).EngineId.Should().Be("shotstack");
        // Slideshow scene must produce StaticImage assets, not 2.5D images.
        result.AssetPlan.StaticImageCount.Should().BeGreaterThan(0);
    }
}
