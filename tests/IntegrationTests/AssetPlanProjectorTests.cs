// VL.cog.assetplan — functional facts for AssetPlanProjector.
//
// Locks the architecture-review correction:
//   • Render mode decides asset media form (2.5D=image, Blender=3D, Slideshow=static)
//   • Asset pipeline is independent of engine (typed contract in/out)
//   • No assets generated for unroutable scenes (cost guard)
//   • Dedup across scenes (same character in 3 scenes = 1 requirement)
//   • Determinism (replayable for feedback ledgers)

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class AssetPlanProjectorTests
{
    // ─── Builders ────────────────────────────────────────────────────────

    private static SceneRenderModeDecision Decide(int n, RenderMode m) =>
        new(n, m, 0.85f, new[] { "test" });

    private static SceneRenderPlan ModePlan(params SceneRenderModeDecision[] decisions) =>
        new(Guid.NewGuid(), decisions, DateTimeOffset.UtcNow);

    private static RenderEngineRoutingPlan Route(SceneRenderPlan plan, params (string id, RenderMode[] modes, bool isAsync)[] caps)
    {
        var capabilities = caps.Select(c =>
            new RenderEngineCapability(c.id, c.modes, c.isAsync, 32, 0, true, 0)).ToArray();
        return RenderEngineRouter.Plan(JobRenderModeProfiler.Build(plan), plan, capabilities);
    }

    private static SceneAssetIntent Intent(int n,
        string[]? chars = null, string[]? props = null, string? bg = null,
        bool voice = false, bool bgm = false) =>
        new(n, chars ?? Array.Empty<string>(), props ?? Array.Empty<string>(), bg, voice, bgm);

    // ─── Mode → Media Form mapping ───────────────────────────────────────

    [Theory]
    [InlineData(RenderMode.Slideshow,           AssetMediaForm.StaticImage)]
    [InlineData(RenderMode.Parallax2_5D,       AssetMediaForm.Image)]
    [InlineData(RenderMode.CharacterAnimated,   AssetMediaForm.Image)]
    [InlineData(RenderMode.WorldSim,            AssetMediaForm.Image)]
    [InlineData(RenderMode.BlenderParametric,   AssetMediaForm.Model3D)]
    [InlineData(RenderMode.BlenderAutoDirected, AssetMediaForm.Model3D)]
    public void MapVisualMediaForm_IsLockedByReview(RenderMode mode, AssetMediaForm expected) =>
        AssetPlanProjector.MapVisualMediaForm(mode).Should().Be(expected);

    // ─── Smoke: single scene ─────────────────────────────────────────────

    [Fact]
    public void Project_SingleCinematicScene_EmitsImageRequirements()
    {
        var modePlan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        var intents = new[] { Intent(1, chars: new[] { "priest" }, bg: "temple", voice: true) };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.IsEmpty.Should().BeFalse();
        plan.Bindings.Should().HaveCount(3); // priest, temple, voice
        plan.Bindings.Where(b => b.Role == "character").Single().MediaForm.Should().Be(AssetMediaForm.Image);
        plan.Bindings.Where(b => b.Role == "background").Single().MediaForm.Should().Be(AssetMediaForm.Image);
        plan.Bindings.Where(b => b.Role == "voice").Single().MediaForm.Should().Be(AssetMediaForm.Audio);
    }

    [Fact]
    public void Project_BlenderScene_EmitsModel3DRequirements_ForVisualsOnly()
    {
        var modePlan = ModePlan(Decide(1, RenderMode.BlenderParametric));
        var routing = Route(modePlan, ("blender", new[] { RenderMode.BlenderParametric }, true));
        var intents = new[] { Intent(1, chars: new[] { "warrior" }, bg: "battlefield", voice: true) };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.Model3DCount.Should().Be(2);   // warrior + battlefield
        plan.AudioCount.Should().Be(1);     // voice still Audio (mode-independent)
        plan.Image2DCount.Should().Be(0);
    }

    [Fact]
    public void Project_SlideshowScene_EmitsStaticImageRequirements()
    {
        var modePlan = ModePlan(Decide(1, RenderMode.Slideshow));
        var routing = Route(modePlan, ("shotstack", new[] { RenderMode.Slideshow }, false));
        var intents = new[] { Intent(1, chars: new[] { "host" }, bg: "studio") };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.StaticImageCount.Should().Be(2);
        plan.Image2DCount.Should().Be(0);
        plan.Model3DCount.Should().Be(0);
    }

    // ─── Dedup across scenes ─────────────────────────────────────────────

    [Fact]
    public void Project_SameCharacterAcrossScenes_DedupesToOneRequirement_BindingListsAllScenes()
    {
        var modePlan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.Parallax2_5D),
            Decide(3, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }),
            Intent(2, chars: new[] { "priest" }),
            Intent(3, chars: new[] { "priest" }),
        };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.CharacterRequirementCount.Should().Be(1);
        plan.Bindings.Single(b => b.Role == "character").SceneNumbers.Should().Equal(new[] { 1, 2, 3 });
    }

    [Fact]
    public void Project_SameCharacterDifferentMediaForms_AreSeparateSlots()
    {
        // Priest appears in a 2.5D scene AND a Blender scene — must
        // produce two separate requirements (image AND model3d).
        var modePlan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.BlenderParametric));
        var routing = Route(modePlan,
            ("ffmpeg",  new[] { RenderMode.Parallax2_5D }, false),
            ("blender", new[] { RenderMode.BlenderParametric }, true));
        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }),
            Intent(2, chars: new[] { "priest" }),
        };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.CharacterRequirementCount.Should().Be(2);
        plan.Image2DCount.Should().Be(1);
        plan.Model3DCount.Should().Be(1);
    }

    [Fact]
    public void Project_IdentityIsCaseInsensitive_DedupesAcrossCasings()
    {
        var modePlan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        var intents = new[]
        {
            Intent(1, chars: new[] { "Priest" }),
            Intent(2, chars: new[] { "PRIEST" }),
        };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.CharacterRequirementCount.Should().Be(1);
        plan.Bindings.Single().Identity.Should().Be("priest");
    }

    // ─── Cost guard: unroutable scenes ───────────────────────────────────

    [Fact]
    public void Project_UnroutableScene_ContributesZeroRequirements_CostGuard()
    {
        // Scene 2 is unroutable (no engine); it must NOT pay to generate assets.
        var modePlan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.BlenderAutoDirected));
        // No engine for Blender, custom no-fallback policy → scene 2 unroutable.
        var caps = new[] { new RenderEngineCapability("ffmpeg", new[] { RenderMode.Parallax2_5D }, false, 32, 0, true, 0) };
        var routing = RenderEngineRouter.Plan(
            JobRenderModeProfiler.Build(modePlan), modePlan, caps, _ => null);
        routing.UnroutableSceneNumbers.Should().Equal(new[] { 2 });

        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }),
            Intent(2, chars: new[] { "demon-king" }, bg: "underworld"), // would-be expensive 3D assets
        };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.Bindings.Should().OnlyContain(b => b.SceneNumbers.All(s => s != 2));
        plan.Model3DCount.Should().Be(0);
        plan.SkippedSceneNumbers.Should().Equal(new[] { 2 });
    }

    [Fact]
    public void Project_AllScenesUnroutable_ProducesEmptyPlan()
    {
        var modePlan = ModePlan(Decide(1, RenderMode.BlenderAutoDirected));
        var routing = RenderEngineRouter.Plan(
            JobRenderModeProfiler.Build(modePlan), modePlan,
            Array.Empty<RenderEngineCapability>(), _ => null);

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing,
            new[] { Intent(1, chars: new[] { "x" }, bg: "y", voice: true, bgm: true) });

        plan.IsEmpty.Should().BeTrue();
        plan.Bindings.Should().BeEmpty();
        plan.Requirements.Should().BeEmpty();
    }

    // ─── Fallback honors EFFECTIVE mode ──────────────────────────────────

    [Fact]
    public void Project_BlenderFallbackToCinematic_EmitsImageRequirements_NotModel3D()
    {
        // Critic-pinned default fallback: Blender → Parallax2_5D when
        // Blender engine is missing. Asset plan must follow the EFFECTIVE
        // mode, not the original — otherwise we'd burn budget making 3D
        // models nobody will render.
        var modePlan = ModePlan(Decide(1, RenderMode.BlenderParametric));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        routing.Assignments.Single().UsedFallback.Should().BeTrue();
        routing.Assignments.Single().EffectiveMode.Should().Be(RenderMode.Parallax2_5D);

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing,
            new[] { Intent(1, chars: new[] { "priest" }) });

        plan.Image2DCount.Should().Be(1);
        plan.Model3DCount.Should().Be(0);
    }

    // ─── Audio is mode-independent ───────────────────────────────────────

    [Fact]
    public void Project_VoiceAndBgm_AreAlwaysAudio_RegardlessOfMode()
    {
        var modePlan = ModePlan(
            Decide(1, RenderMode.BlenderParametric),
            Decide(2, RenderMode.Slideshow),
            Decide(3, RenderMode.Parallax2_5D));
        var routing = Route(modePlan,
            ("ffmpeg",   new[] { RenderMode.Parallax2_5D }, false),
            ("shotstack",new[] { RenderMode.Slideshow },     false),
            ("blender",  new[] { RenderMode.BlenderParametric }, true));
        var intents = new[]
        {
            Intent(1, voice: true, bgm: true),
            Intent(2, voice: true),
            Intent(3, voice: true, bgm: true),
        };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        plan.AudioCount.Should().Be(5); // 3 voice + 2 bgm
        plan.Bindings.Where(b => b.Role is "voice" or "bgm")
            .Should().OnlyContain(b => b.MediaForm == AssetMediaForm.Audio);
    }

    // ─── Slot-id convention ──────────────────────────────────────────────

    [Fact]
    public void Project_SlotIdFormat_IsRoleColonIdentityColonMediaForm()
    {
        var modePlan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing,
            new[] { Intent(1, chars: new[] { "priest" }, props: new[] { "lamp" }, bg: "temple") });

        var ids = plan.Bindings.Select(b => b.SlotId).ToArray();
        ids.Should().Contain("character:priest:image");
        ids.Should().Contain("prop:lamp:image");
        ids.Should().Contain("background:temple:image");
    }

    // ─── Determinism + composition ───────────────────────────────────────

    [Fact]
    public void Project_Determinism_RepeatedCallsByteIdentical()
    {
        var modePlan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.BlenderParametric),
            Decide(3, RenderMode.Slideshow));
        var routing = Route(modePlan,
            ("ffmpeg",   new[] { RenderMode.Parallax2_5D }, false),
            ("blender",  new[] { RenderMode.BlenderParametric }, true),
            ("shotstack",new[] { RenderMode.Slideshow },     false));
        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }, bg: "temple", voice: true),
            Intent(2, chars: new[] { "warrior" }, voice: true),
            Intent(3, chars: new[] { "host" }, bg: "studio", bgm: true),
        };

        var jobId = Guid.NewGuid();
        var a = AssetPlanProjector.Project(jobId, modePlan, routing, intents);
        var b = AssetPlanProjector.Project(jobId, modePlan, routing, intents);

        // Records hold IReadOnlyList<int> SceneNumbers — built-in record
        // equality uses reference equality on those, so compare structurally.
        a.Bindings.Should().HaveCount(b.Bindings.Count);
        for (int i = 0; i < a.Bindings.Count; i++)
        {
            a.Bindings[i].SlotId.Should().Be(b.Bindings[i].SlotId);
            a.Bindings[i].Role.Should().Be(b.Bindings[i].Role);
            a.Bindings[i].Identity.Should().Be(b.Bindings[i].Identity);
            a.Bindings[i].MediaForm.Should().Be(b.Bindings[i].MediaForm);
            a.Bindings[i].SceneNumbers.Should().Equal(b.Bindings[i].SceneNumbers);
        }
        a.Requirements.Select(r => r.SlotId).Should().Equal(b.Requirements.Select(r => r.SlotId));
    }

    [Fact]
    public void Project_Output_IsSortedBySlotId_Stable()
    {
        // Slot ordering is the only thing the contract pins. Make sure
        // it's truly ordinal-sorted so downstream queues see deterministic input.
        var modePlan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing,
            new[] { Intent(1, chars: new[] { "z-char", "a-char" }, props: new[] { "m-prop" }, bg: "k-bg") });

        var ids = plan.Bindings.Select(b => b.SlotId).ToArray();
        ids.Should().BeInAscendingOrder();
    }

    [Fact]
    public void Project_FeedsAssetReuseEngine_ContractMatch_EndToEnd()
    {
        // CAPSTONE: project → reuse engine → readiness rollup. Locks the
        // composition so future refactors can't break the typed handoff.
        var modePlan = ModePlan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        var intents = new[]
        {
            Intent(1, chars: new[] { "priest" }, bg: "temple"),
            Intent(2, chars: new[] { "priest" }, bg: "temple"),
        };

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, intents);

        // Hand requirements straight into the reuse engine. Every slot
        // gets a high-quality candidate → all Reuse → IsReadyToRender=true.
        var verdicts = plan.Requirements.Select(req =>
            AssetReuseEngine.Decide(req,
                new[] { new AssetCandidate("a-" + req.SlotId, 0.95, 0.90, false) })).ToArray();

        var readiness = AssetReuseEngine.Rollup(verdicts);
        readiness.IsReadyToRender.Should().BeTrue();
        readiness.ReuseCount.Should().Be(plan.Requirements.Count);
    }

    // ─── Defensive ───────────────────────────────────────────────────────

    [Fact]
    public void Project_NullArgs_Throw()
    {
        var modePlan = ModePlan(Decide(1, RenderMode.Slideshow));
        var routing = Route(modePlan, ("shotstack", new[] { RenderMode.Slideshow }, false));

        FluentActions.Invoking(() => AssetPlanProjector.Project(Guid.NewGuid(), null!, routing, Array.Empty<SceneAssetIntent>()))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => AssetPlanProjector.Project(Guid.NewGuid(), modePlan, null!, Array.Empty<SceneAssetIntent>()))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing, null!))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Project_MissingIntent_Skips_DoesNotThrow()
    {
        // Defensive: scene exists in modePlan + routing but no intent supplied.
        var modePlan = ModePlan(Decide(1, RenderMode.Parallax2_5D), Decide(2, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));

        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing,
            new[] { Intent(1, chars: new[] { "priest" }) }); // scene 2 omitted

        plan.IsEmpty.Should().BeFalse();
        plan.Bindings.Should().HaveCount(1);
    }

    [Fact]
    public void Project_BlankIdentities_AreSkipped()
    {
        var modePlan = ModePlan(Decide(1, RenderMode.Parallax2_5D));
        var routing = Route(modePlan, ("ffmpeg", new[] { RenderMode.Parallax2_5D }, false));
        var plan = AssetPlanProjector.Project(Guid.NewGuid(), modePlan, routing,
            new[] { Intent(1, chars: new[] { "", "   ", "priest" }, bg: "  ") });

        plan.Bindings.Should().HaveCount(1);
        plan.Bindings.Single().Identity.Should().Be("priest");
    }
}
