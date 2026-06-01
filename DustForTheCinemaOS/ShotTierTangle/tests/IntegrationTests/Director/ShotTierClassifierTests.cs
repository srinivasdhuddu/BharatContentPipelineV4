// BCOS-D6 — Determinism + classification facts for ShotTierClassifier.
//
// Locks:
//   1. Every shipped ShotEngine value (incl. new AiFiller) maps to a tier.
//   2. Tier mapping is the locked Five-Tier matrix (Slideshow→A, Parallax/T2D→B,
//      Eevee/T3D→C, AiFiller→D, Cinematic3D→E).
//   3. Reason string always Ns-prefixed VL.cog.dir.render.route and carries
//      the BeatId.
//   4. Same input → same verdict (pure-static determinism).
//   5. ClassifyAll preserves shot ordering.
//   6. LipSync capability matrix: A,D = false; B (post-D7), C, E = true.
//   7. Unknown engine (cast int) → Ok=false with unclassifiable-engine reason.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class ShotTierClassifierTests
{
    private static ShotEntry Shot(int idx, ShotEngine engine, string beat = "b") =>
        new(
            Index: idx,
            BeatId: beat,
            SceneId: "S1",
            Engine: engine,
            Shot: ShotType.Medium,
            Lens: Lens.Standard35mm,
            Camera: CameraMove.Static,
            Lighting: "natural",
            DurationSec: 4.0,
            VoiceSpeaker: null,
            LipSync: false,
            Emotion: "neutral",
            BgmMood: BgmMood.Calm,
            CutToNext: CutStyle.HardCut,
            EnvironmentId: null,
            Characters: Array.Empty<string>(),
            Dialogue: null,
            Notes: null);

    [Theory]
    [InlineData(ShotEngine.Slideshow,          ShotTier.A_Slideshow)]
    [InlineData(ShotEngine.Parallax2_5D,       ShotTier.B_Parallax25D)]
    [InlineData(ShotEngine.TalkingCharacter2D, ShotTier.B_Parallax25D)]
    [InlineData(ShotEngine.Eevee3D,            ShotTier.C_EeveeXvfb)]
    [InlineData(ShotEngine.TalkingCharacter3D, ShotTier.C_EeveeXvfb)]
    [InlineData(ShotEngine.AiFiller,           ShotTier.D_AiFiller)]
    [InlineData(ShotEngine.Cinematic3D,        ShotTier.E_PhotorealCycles)]
    public void Engine_Maps_To_Locked_Tier(ShotEngine engine, ShotTier expected)
    {
        var v = ShotTierClassifier.Classify(Shot(0, engine));
        v.Ok.Should().BeTrue();
        v.Tier.Should().Be(expected);
        v.Reason.Should().StartWith("VL.cog.dir.render.route|tier-");
    }

    [Fact]
    public void Reason_Carries_BeatId()
    {
        var v = ShotTierClassifier.Classify(Shot(3, ShotEngine.Eevee3D, "S2-b3-temple"));
        v.Reason.Should().EndWith(":S2-b3-temple");
    }

    [Fact]
    public void Classification_Is_Deterministic()
    {
        var s = Shot(7, ShotEngine.Cinematic3D, "hero");
        var v1 = ShotTierClassifier.Classify(s);
        var v2 = ShotTierClassifier.Classify(s);
        v1.Should().Be(v2);
    }

    [Fact]
    public void ClassifyAll_Preserves_Order_And_Index()
    {
        var plan = new ShotPlan(
            PlanId: "p", ScriptId: "sc", TotalDurationSec: 12.0,
            Shots: new[]
            {
                Shot(0, ShotEngine.Slideshow),
                Shot(1, ShotEngine.Parallax2_5D),
                Shot(2, ShotEngine.Cinematic3D),
            },
            CognitiveBundleHash: "stub");

        var verdicts = ShotTierClassifier.ClassifyAll(plan);
        verdicts.Should().HaveCount(3);
        verdicts[0].Tier.Should().Be(ShotTier.A_Slideshow);
        verdicts[1].Tier.Should().Be(ShotTier.B_Parallax25D);
        verdicts[2].Tier.Should().Be(ShotTier.E_PhotorealCycles);
        verdicts.Select(v => v.ShotIndex).Should().ContainInOrder(0, 1, 2);
    }

    [Fact]
    public void Unknown_Engine_Yields_Unclassifiable_Reason_Not_Silent_Fallback()
    {
        // Cast to a value that is not a defined enum member. Charter rule:
        // unknown enum must REFUSE, not silently fallback to a default tier.
        var bogus = (ShotEngine)99;
        var v = ShotTierClassifier.Classify(Shot(0, bogus, "x"));
        v.Ok.Should().BeFalse();
        v.Tier.Should().BeNull();
        v.Reason.Should().Be("VL.cog.dir.render.route|unclassifiable-engine:99:x");
    }

    [Theory]
    [InlineData(ShotTier.A_Slideshow,       false)]
    [InlineData(ShotTier.B_Parallax25D,     true)]  // D7: RealParallaxLipSyncPolicy wired
    [InlineData(ShotTier.C_EeveeXvfb,       true)]
    [InlineData(ShotTier.D_AiFiller,        false)]
    [InlineData(ShotTier.E_PhotorealCycles, true)]
    public void LipSync_Capability_Matrix_Is_Honest(ShotTier tier, bool capable)
    {
        tier.IsLipSyncCapable().Should().Be(capable);
    }
}
