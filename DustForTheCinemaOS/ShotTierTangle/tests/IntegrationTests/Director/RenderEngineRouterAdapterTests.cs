// BCOS-D6 — Determinism + refusal facts for RenderEngineRouterAdapter.
//
// Locks:
//   1. Clean plan inside 5-min/shot + ≤1 Tier-E budget → Ok=true, per-shot
//      Accepted=true with VL.cog.dir.render.route|tier-<a..e> reasons.
//   2. Any shot duration > 300 s → that shot refused with wallclock-overage
//      reason; plan-level Ok=false; remaining shots still emit their verdicts
//      (no short-circuit silence).
//   3. Two Tier-E shots in one film → plan-level refusal with
//      tier-e-clamp-violated reason carrying the actual count.
//   4. LipSync requested on Tier-A → refusal with lipsync-tier-incapable
//      reason (no silent false-flag — closes the brother-caught regression
//      pattern).
//   5. LipSync requested on Tier-C → accepted with LipSyncWillApply=true.
//   6. Bogus enum value → per-shot refused with unclassifiable-engine reason
//      surfaced through to the outcome (router never silently substitutes).
//   7. Default budget is exactly (300.0 s, 1 Tier-E shot) — sealed constant.
//   8. Routing is deterministic: same plan + budget → byte-equal RouteOutcome
//      across repeated calls.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class RenderEngineRouterAdapterTests
{
    private static ShotEntry Shot(
        int idx,
        ShotEngine engine,
        double durationSec = 4.0,
        bool lipSync = false,
        string beat = "b") =>
        new(
            Index: idx,
            BeatId: beat,
            SceneId: "S1",
            Engine: engine,
            Shot: ShotType.Medium,
            Lens: Lens.Standard35mm,
            Camera: CameraMove.Static,
            Lighting: "natural",
            DurationSec: durationSec,
            VoiceSpeaker: null,
            LipSync: lipSync,
            Emotion: "neutral",
            BgmMood: BgmMood.Calm,
            CutToNext: CutStyle.HardCut,
            EnvironmentId: null,
            Characters: Array.Empty<string>(),
            Dialogue: null,
            Notes: null);

    private static ShotPlan Plan(params ShotEntry[] shots) => new(
        PlanId: "f1-tnarc-2026",
        ScriptId: "f1-script-001",
        TotalDurationSec: shots.Sum(s => s.DurationSec),
        Shots: shots,
        CognitiveBundleHash: "stub");

    [Fact]
    public void Default_Budget_Is_Sealed_Five_Minutes_And_One_Tier_E()
    {
        RenderEngineRouterAdapter.DefaultBudget.MaxPerShotWallclockSec.Should().Be(300.0);
        RenderEngineRouterAdapter.DefaultBudget.MaxTierEShotCount.Should().Be(1);
    }

    [Fact]
    public void Clean_Plan_Within_Budget_Accepted()
    {
        var plan = Plan(
            Shot(0, ShotEngine.Slideshow,    durationSec: 4.0,   beat: "intro"),
            Shot(1, ShotEngine.Parallax2_5D, durationSec: 60.0,  beat: "marina"),
            Shot(2, ShotEngine.Eevee3D,      durationSec: 120.0, beat: "kapaleeshwarar"),
            Shot(3, ShotEngine.Cinematic3D,  durationSec: 30.0,  beat: "hero"));

        var r = RenderEngineRouterAdapter.RouteDefault(plan);

        r.Ok.Should().BeTrue();
        r.Refusal.Should().BeNull();
        r.TierEShotCount.Should().Be(1);
        r.ShotOutcomes.Should().AllSatisfy(o =>
        {
            o.Accepted.Should().BeTrue();
            o.Reason.Should().StartWith("VL.cog.dir.render.route|tier-");
        });
    }

    [Fact]
    public void Wallclock_Overage_Refused_Per_Shot()
    {
        var plan = Plan(
            Shot(0, ShotEngine.Parallax2_5D, durationSec: 60.0, beat: "ok"),
            Shot(1, ShotEngine.Cinematic3D,  durationSec: 360.0, beat: "too-long"),
            Shot(2, ShotEngine.Slideshow,    durationSec: 3.0,  beat: "trailing"));

        var r = RenderEngineRouterAdapter.RouteDefault(plan);

        r.Ok.Should().BeFalse();
        r.Refusal.Should().StartWith("VL.cog.dir.render.route|wallclock-overage:");
        r.Refusal.Should().Contain("too-long");
        r.ShotOutcomes[0].Accepted.Should().BeTrue();
        r.ShotOutcomes[1].Accepted.Should().BeFalse();
        r.ShotOutcomes[1].Reason.Should().Contain("wallclock-overage:360.0s>300.0s");
        // Trailing shot still gets its verdict — no short-circuit silence.
        r.ShotOutcomes[2].Accepted.Should().BeTrue();
    }

    [Fact]
    public void Two_TierE_Shots_Refused_By_Clamp()
    {
        var plan = Plan(
            Shot(0, ShotEngine.Cinematic3D, durationSec: 30.0, beat: "hero-1"),
            Shot(1, ShotEngine.Cinematic3D, durationSec: 30.0, beat: "hero-2"));

        var r = RenderEngineRouterAdapter.RouteDefault(plan);

        r.Ok.Should().BeFalse();
        r.TierEShotCount.Should().Be(2);
        r.Refusal.Should().Be("VL.cog.dir.render.route|tier-e-clamp-violated:2>1:f1-tnarc-2026");
        // Per-shot decisions stay accepted (the violation is plan-level).
        r.ShotOutcomes.Should().AllSatisfy(o => o.Accepted.Should().BeTrue());
    }

    [Fact]
    public void LipSync_On_TierA_Refused_Not_Silently_False_Flagged()
    {
        var plan = Plan(
            Shot(0, ShotEngine.Slideshow, durationSec: 4.0, lipSync: true, beat: "talking-card"));

        var r = RenderEngineRouterAdapter.RouteDefault(plan);

        r.Ok.Should().BeFalse();
        r.ShotOutcomes[0].Accepted.Should().BeFalse();
        r.ShotOutcomes[0].LipSyncRequested.Should().BeTrue();
        r.ShotOutcomes[0].LipSyncWillApply.Should().BeFalse();
        r.ShotOutcomes[0].Reason.Should().Be(
            "VL.cog.dir.render.route|lipsync-tier-incapable:tier-a:talking-card");
    }

    [Fact]
    public void LipSync_On_TierC_Accepted_And_Will_Apply()
    {
        var plan = Plan(
            Shot(0, ShotEngine.TalkingCharacter3D, durationSec: 8.0, lipSync: true, beat: "ethan-line"));

        var r = RenderEngineRouterAdapter.RouteDefault(plan);

        r.Ok.Should().BeTrue();
        r.ShotOutcomes[0].LipSyncRequested.Should().BeTrue();
        r.ShotOutcomes[0].LipSyncWillApply.Should().BeTrue();
        r.ShotOutcomes[0].Tier.Should().Be(ShotTier.C_EeveeXvfb);
    }

    [Fact]
    public void Bogus_Engine_Refusal_Surfaced_Through_Outcome()
    {
        var plan = Plan(
            Shot(0, (ShotEngine)42, durationSec: 5.0, beat: "x"));

        var r = RenderEngineRouterAdapter.RouteDefault(plan);

        r.Ok.Should().BeFalse();
        r.ShotOutcomes[0].Accepted.Should().BeFalse();
        r.ShotOutcomes[0].Reason.Should().Be(
            "VL.cog.dir.render.route|unclassifiable-engine:42:x");
    }

    [Fact]
    public void Routing_Is_Deterministic()
    {
        var plan = Plan(
            Shot(0, ShotEngine.Slideshow,            durationSec: 4.0),
            Shot(1, ShotEngine.TalkingCharacter3D,   durationSec: 8.0, lipSync: true),
            Shot(2, ShotEngine.Cinematic3D,          durationSec: 30.0));

        var r1 = RenderEngineRouterAdapter.RouteDefault(plan);
        var r2 = RenderEngineRouterAdapter.RouteDefault(plan);

        // Records carrying IReadOnlyList collapse to reference equality on the
        // list field; compare structurally instead.
        r1.Ok.Should().Be(r2.Ok);
        r1.Refusal.Should().Be(r2.Refusal);
        r1.TierEShotCount.Should().Be(r2.TierEShotCount);
        r1.ShotOutcomes.Should().BeEquivalentTo(r2.ShotOutcomes, opt => opt.WithStrictOrdering());
    }
}
