// Bharat Cinema OS - PAE - SceneComposer §3.3b tests.
//
// Coverage:
//   Determinism / byte-replay:
//     * Identical SceneInput -> byte-identical SceneSpec hash + sig.
//     * Different ShotId -> different SceneSpec hash.
//     * Different PropSeed -> different SceneSpec hash (props shift).
//     * Different EnvironmentArchetypeId -> different SceneSpec hash.
//     * Different MaterialBindingHash -> different SceneSpec hash.
//   Foot-IK to env ground:
//     * Each CharacterPlacement.Z equals env.GroundElevationCm.
//     * For ForestPond (negative ground), characters sit sunken.
//   Camera framing semantics:
//     * Attention=0 -> distance 400cm, focal 35mm.
//     * Attention=100 -> distance ~120cm, focal 85mm.
//     * Camera looks at focal character anchor.
//   Three-light rig:
//     * Each light is non-zero lumens for non-PalaceHall envs.
//     * Fill lumens = half of key lumens.
//     * Rim lumens = a third of key lumens (integer truncation OK).
//   Props:
//     * Prop count is bounded by 256.
//     * No prop sits closer than 80cm to any character anchor
//       (foot-IK clearance preserved).
//     * Identical (env, propSeed, extent, blocking) -> identical props.
//     * Different propSeed -> at least one prop differs.
//   Signing:
//     * Verify(true) on freshly composed spec.
//     * Tampered FocalLengthMm breaks Verify.
//     * Empty SceneHash / empty Signature returns Verify=false.
//   Refusals (no quiet downgrade):
//     * plan-hash-empty / shot-id-empty / material-binding-empty /
//       utc-empty / blocking-empty / focal-role-empty /
//       focal-role-not-in-blocking / attention-out-of-range.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Scene-Composer")]
public sealed class SceneComposerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Utc = "2026-05-04T12:00:00Z";
    private const string PlanHash =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MatBind =
        "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static SceneInput BasicInput(
        EnvironmentArchetypeId env = EnvironmentArchetypeId.VillageSquare,
        string shotId = "shot-001",
        int attention = 40,
        int propSeed = 17,
        string focal = "hero")
    {
        return new SceneInput(
            PlanHashBlake2b: PlanHash,
            ShotId: shotId,
            Environment: env,
            MaterialBindingHashBlake2b: MatBind,
            Blocking: new[]
            {
                new SceneBlocking("hero", "h-hash", 0, 0, 0),
                new SceneBlocking("ally", "a-hash", 120, 80, 90),
            },
            FocalRole: focal,
            AttentionIntensity: attention,
            PropSeed: propSeed,
            CreatedUtcIso: Utc);
    }

    [Fact]
    public void Compose_IsByteIdenticalForIdenticalInput()
    {
        var a = SceneComposer.Compose(BasicInput(), D, E, N);
        var b = SceneComposer.Compose(BasicInput(), D, E, N);
        a.SceneHashBlake2b.Should().Be(b.SceneHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Theory]
    [InlineData("shot-001", "shot-002")]
    public void Compose_DifferentShotId_ChangesHash(string a, string b)
    {
        var sa = SceneComposer.Compose(BasicInput(shotId: a), D, E, N);
        var sb = SceneComposer.Compose(BasicInput(shotId: b), D, E, N);
        sa.SceneHashBlake2b.Should().NotBe(sb.SceneHashBlake2b);
    }

    [Fact]
    public void Compose_DifferentPropSeed_ChangesHash()
    {
        var sa = SceneComposer.Compose(BasicInput(propSeed: 11), D, E, N);
        var sb = SceneComposer.Compose(BasicInput(propSeed: 99), D, E, N);
        sa.SceneHashBlake2b.Should().NotBe(sb.SceneHashBlake2b);
    }

    [Fact]
    public void Compose_DifferentEnvironment_ChangesHash()
    {
        var sa = SceneComposer.Compose(
            BasicInput(env: EnvironmentArchetypeId.VillageSquare), D, E, N);
        var sb = SceneComposer.Compose(
            BasicInput(env: EnvironmentArchetypeId.MountainValley), D, E, N);
        sa.SceneHashBlake2b.Should().NotBe(sb.SceneHashBlake2b);
        sa.EnvironmentRecipeHashBlake2b.Should().NotBe(sb.EnvironmentRecipeHashBlake2b);
    }

    [Fact]
    public void Compose_DifferentMaterialBindingHash_ChangesHash()
    {
        var a = BasicInput();
        var b = a with
        {
            MaterialBindingHashBlake2b =
                "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc",
        };
        var sa = SceneComposer.Compose(a, D, E, N);
        var sb = SceneComposer.Compose(b, D, E, N);
        sa.SceneHashBlake2b.Should().NotBe(sb.SceneHashBlake2b);
    }

    [Fact]
    public void FootIk_PlacesCharactersOnEnvGroundPlane()
    {
        var s = SceneComposer.Compose(
            BasicInput(env: EnvironmentArchetypeId.ForestPond), D, E, N);
        // ForestPond ground elevation = -40 cm.
        foreach (var c in s.Characters)
            c.PositionZCm.Should().Be(-40);

        var s2 = SceneComposer.Compose(
            BasicInput(env: EnvironmentArchetypeId.VillageSquare), D, E, N);
        foreach (var c in s2.Characters)
            c.PositionZCm.Should().Be(0);
    }

    [Fact]
    public void Camera_AtZeroAttention_IsWideAndFar()
    {
        var s = SceneComposer.Compose(BasicInput(attention: 0), D, E, N);
        s.Camera.FocalLengthMm.Should().Be(35);
        // Hero anchor = (0,0,0); facing=0deg (north); camera positioned
        // BEHIND focal along facing axis at 400cm.
        // For facing=0: dx=0, dy=400 => camPos = anchor - (0, 400) = (0, -400).
        s.Camera.PositionXCm.Should().Be(0);
        s.Camera.PositionYCm.Should().Be(-400);
        s.Camera.LookAtXCm.Should().Be(0);
        s.Camera.LookAtYCm.Should().Be(0);
    }

    [Fact]
    public void Camera_AtFullAttention_IsTightAndClose()
    {
        var s = SceneComposer.Compose(BasicInput(attention: 100), D, E, N);
        s.Camera.FocalLengthMm.Should().Be(85);
        // At intensity=100 distance = 120cm; with facing=0 -> camPosY=-120.
        s.Camera.PositionYCm.Should().Be(-120);
    }

    [Fact]
    public void Lights_KeyFillRim_HaveExpectedLumenRatios()
    {
        var s = SceneComposer.Compose(BasicInput(), D, E, N);
        s.KeyLight.Role.Should().Be("key");
        s.FillLight.Role.Should().Be("fill");
        s.RimLight.Role.Should().Be("rim");
        s.KeyLight.Lumens.Should().BeGreaterThan(0);
        s.FillLight.Lumens.Should().Be(s.KeyLight.Lumens / 2);
        s.RimLight.Lumens.Should().Be(s.KeyLight.Lumens / 3);
    }

    [Fact]
    public void Props_AreBoundedAndAvoidCharacterAnchors()
    {
        var s = SceneComposer.Compose(BasicInput(), D, E, N);
        s.Props.Count.Should().BeLessThanOrEqualTo(256);

        foreach (var p in s.Props)
        {
            foreach (var c in s.Characters)
            {
                long dx = p.PositionXCm - c.PositionXCm;
                long dy = p.PositionYCm - c.PositionYCm;
                long distSq = dx * dx + dy * dy;
                // 80cm clearance — characters' personal space.
                distSq.Should().BeGreaterThanOrEqualTo(80L * 80L,
                    "prop {0} must clear character {1}", p.Slot, c.Role);
            }
        }
    }

    [Fact]
    public void Props_IdenticalInputs_ProduceIdenticalLayout()
    {
        var a = SceneComposer.Compose(BasicInput(propSeed: 42), D, E, N);
        var b = SceneComposer.Compose(BasicInput(propSeed: 42), D, E, N);
        a.Props.Should().BeEquivalentTo(b.Props,
            o => o.WithStrictOrdering());
    }

    [Fact]
    public void Props_DifferentPropSeed_ShiftsLayout()
    {
        var a = SceneComposer.Compose(BasicInput(propSeed: 1), D, E, N);
        var b = SceneComposer.Compose(BasicInput(propSeed: 1000), D, E, N);
        // At least one prop must differ in position.
        bool anyDifferent = a.Props
            .Zip(b.Props, (pa, pb) =>
                pa.PositionXCm != pb.PositionXCm ||
                pa.PositionYCm != pb.PositionYCm)
            .Any(x => x);
        anyDifferent.Should().BeTrue();
    }

    [Fact]
    public void Verify_RoundTrip()
    {
        var s = SceneComposer.Compose(BasicInput(), D, E, N);
        SceneComposer.Verify(s, E, N).Should().BeTrue();
    }

    [Fact]
    public void Verify_TamperedFocalLength_Fails()
    {
        var s = SceneComposer.Compose(BasicInput(), D, E, N);
        var tampered = s with { Camera = s.Camera with { FocalLengthMm = 999 } };
        SceneComposer.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_EmptyHashOrSig_ReturnsFalse()
    {
        var s = SceneComposer.Compose(BasicInput(), D, E, N);
        SceneComposer.Verify(s with { SceneHashBlake2b = "" }, E, N).Should().BeFalse();
        SceneComposer.Verify(s with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Theory]
    [InlineData("", "shot-001", "mb", "2026-05-04T12:00:00Z", true, "hero", 40, "plan-hash-empty")]
    [InlineData("ph", "", "mb", "2026-05-04T12:00:00Z", true, "hero", 40, "shot-id-empty")]
    [InlineData("ph", "shot-001", "", "2026-05-04T12:00:00Z", true, "hero", 40, "material-binding-empty")]
    [InlineData("ph", "shot-001", "mb", "", true, "hero", 40, "utc-empty")]
    [InlineData("ph", "shot-001", "mb", "2026-05-04T12:00:00Z", false, "hero", 40, "blocking-empty")]
    [InlineData("ph", "shot-001", "mb", "2026-05-04T12:00:00Z", true, "", 40, "focal-role-empty")]
    [InlineData("ph", "shot-001", "mb", "2026-05-04T12:00:00Z", true, "hero", -1, "attention-out-of-range")]
    [InlineData("ph", "shot-001", "mb", "2026-05-04T12:00:00Z", true, "hero", 101, "attention-out-of-range")]
    public void Compose_RefusalsTheory(
        string plan, string shot, string mat, string utc,
        bool hasBlocking, string focal, int attention, string reason)
    {
        IReadOnlyList<SceneBlocking> blocking = hasBlocking
            ? new[] { new SceneBlocking("hero", "h", 0, 0, 0) }
            : Array.Empty<SceneBlocking>();
        var input = new SceneInput(
            PlanHashBlake2b: plan,
            ShotId: shot,
            Environment: EnvironmentArchetypeId.VillageSquare,
            MaterialBindingHashBlake2b: mat,
            Blocking: blocking,
            FocalRole: focal,
            AttentionIntensity: attention,
            PropSeed: 17,
            CreatedUtcIso: utc);
        Action act = () => SceneComposer.Compose(input, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage($"rcos.scene|refused|reason={reason}*");
    }

    [Fact]
    public void Compose_FocalRoleNotInBlocking_Refuses()
    {
        Action act = () => SceneComposer.Compose(
            BasicInput(focal: "ghost-character"), D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("rcos.scene|refused|reason=focal-role-not-in-blocking*");
    }
}
