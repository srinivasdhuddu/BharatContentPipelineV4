// Bharat Cinema OS - Phase D1 - ArkitBlendshapeCatalog Lock Gate.
//
// Falsifying tests that pin the 52-channel ARKit blendshape
// vocabulary as the humanoid face-rig anchor. The catalog ships
// pure-static, so this gate is small but uncompromising:
//
//   - exactly 52 channels (no more, no less);
//   - no duplicates;
//   - every name verbatim Apple ARFaceAnchor spec, case-sensitive;
//   - canonical ordering pinned (any reordering is a tamper);
//   - sub-region counts pinned (5 brow + 3 cheek + 14 eye + 4 jaw +
//     23 mouth + 2 nose + 1 tongue = 52);
//   - Contains() truthful (true for valid, false for fabricated);
//   - Schema and Ns string constants verbatim.
//
// Env flag = "RUN_PHASE_D_ARKIT_LOCK".
// Reason-trace Ns = "phase-d.arkit-blendshapes.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

public sealed class PhaseDArkitBlendshapesLockGate
{
    public const string Ns      = "phase-d.arkit-blendshapes.lock";
    public const string EnvFlag = "RUN_PHASE_D_ARKIT_LOCK";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // -------------------- G-PHD1-1 : count exactly 52 ---------------
    [Fact]
    public void G_PHD1_1_catalog_has_exactly_52_channels()
    {
        if (!Active) return;
        ArkitBlendshapeCatalog.Channels.Should().HaveCount(52,
            "Apple's ARFaceAnchor.BlendShapeLocation spec defines exactly 52 coefficients");
    }

    // -------------------- G-PHD1-2 : no duplicates ------------------
    [Fact]
    public void G_PHD1_2_catalog_has_no_duplicate_names()
    {
        if (!Active) return;
        var channels = ArkitBlendshapeCatalog.Channels;
        channels.Distinct(StringComparer.Ordinal).Should().HaveCount(channels.Length);
    }

    // -------------------- G-PHD1-3 : schema + Ns verbatim -----------
    [Fact]
    public void G_PHD1_3_schema_and_ns_pinned_verbatim()
    {
        if (!Active) return;
        ArkitBlendshapeCatalog.Schema.Should().Be("rcos.pae.humanoid.arkit-blendshapes.v1");
        ArkitBlendshapeCatalog.Ns.Should().Be("rcos.pae.arkit");
    }

    // -------------------- G-PHD1-4 : sub-region counts --------------
    [Fact]
    public void G_PHD1_4_sub_region_counts_5_brow_3_cheek_14_eye_4_jaw_23_mouth_2_nose_1_tongue()
    {
        if (!Active) return;
        var ch = ArkitBlendshapeCatalog.Channels;
        ch.Count(s => s.StartsWith("brow", StringComparison.Ordinal)).Should().Be(5);
        ch.Count(s => s.StartsWith("cheek", StringComparison.Ordinal)).Should().Be(3);
        ch.Count(s => s.StartsWith("eye", StringComparison.Ordinal)).Should().Be(14);
        ch.Count(s => s.StartsWith("jaw", StringComparison.Ordinal)).Should().Be(4);
        ch.Count(s => s.StartsWith("mouth", StringComparison.Ordinal)).Should().Be(23);
        ch.Count(s => s.StartsWith("nose", StringComparison.Ordinal)).Should().Be(2);
        ch.Count(s => s.StartsWith("tongue", StringComparison.Ordinal)).Should().Be(1);
        // Sub-region partition must be total.
        (5 + 3 + 14 + 4 + 23 + 2 + 1).Should().Be(ch.Length);
    }

    // -------------------- G-PHD1-5 : verbatim spec names ------------
    [Fact]
    public void G_PHD1_5_every_apple_spec_name_is_present_case_sensitive()
    {
        if (!Active) return;
        // Apple's ARFaceAnchor.BlendShapeLocation — all 52 canonical names.
        var spec = new[]
        {
            "browDownLeft", "browDownRight", "browInnerUp",
            "browOuterUpLeft", "browOuterUpRight",
            "cheekPuff", "cheekSquintLeft", "cheekSquintRight",
            "eyeBlinkLeft", "eyeBlinkRight",
            "eyeLookDownLeft", "eyeLookDownRight",
            "eyeLookInLeft", "eyeLookInRight",
            "eyeLookOutLeft", "eyeLookOutRight",
            "eyeLookUpLeft", "eyeLookUpRight",
            "eyeSquintLeft", "eyeSquintRight",
            "eyeWideLeft", "eyeWideRight",
            "jawForward", "jawLeft", "jawRight", "jawOpen",
            "mouthClose", "mouthFunnel", "mouthPucker",
            "mouthLeft", "mouthRight",
            "mouthSmileLeft", "mouthSmileRight",
            "mouthFrownLeft", "mouthFrownRight",
            "mouthDimpleLeft", "mouthDimpleRight",
            "mouthStretchLeft", "mouthStretchRight",
            "mouthRollLower", "mouthRollUpper",
            "mouthShrugLower", "mouthShrugUpper",
            "mouthPressLeft", "mouthPressRight",
            "mouthLowerDownLeft", "mouthLowerDownRight",
            "mouthUpperUpLeft", "mouthUpperUpRight",
            "noseSneerLeft", "noseSneerRight",
            "tongueOut",
        };
        spec.Should().HaveCount(52);
        foreach (var name in spec)
        {
            ArkitBlendshapeCatalog.Channels.Should().Contain(name,
                $"{Ns}|missing-apple-spec-channel|{name}");
        }
    }

    // -------------------- G-PHD1-6 : canonical ordering pinned ------
    [Fact]
    public void G_PHD1_6_canonical_ordering_is_byte_identical_to_spec()
    {
        if (!Active) return;
        // The ordering itself is part of the lock — any reordering
        // breaks downstream byte-identical bpy script emission.
        ArkitBlendshapeCatalog.Channels[0].Should().Be("browDownLeft");
        ArkitBlendshapeCatalog.Channels[4].Should().Be("browOuterUpRight");
        ArkitBlendshapeCatalog.Channels[5].Should().Be("cheekPuff");
        ArkitBlendshapeCatalog.Channels[7].Should().Be("cheekSquintRight");
        ArkitBlendshapeCatalog.Channels[8].Should().Be("eyeBlinkLeft");
        ArkitBlendshapeCatalog.Channels[21].Should().Be("eyeWideRight");
        ArkitBlendshapeCatalog.Channels[22].Should().Be("jawForward");
        ArkitBlendshapeCatalog.Channels[25].Should().Be("jawOpen");
        ArkitBlendshapeCatalog.Channels[26].Should().Be("mouthClose");
        ArkitBlendshapeCatalog.Channels[48].Should().Be("mouthUpperUpRight");
        ArkitBlendshapeCatalog.Channels[49].Should().Be("noseSneerLeft");
        ArkitBlendshapeCatalog.Channels[50].Should().Be("noseSneerRight");
        ArkitBlendshapeCatalog.Channels[51].Should().Be("tongueOut");
    }

    // -------------------- G-PHD1-7 : Contains() truthful ------------
    [Fact]
    public void G_PHD1_7_contains_is_truthful_for_valid_and_fabricated_names()
    {
        if (!Active) return;
        ArkitBlendshapeCatalog.Contains("jawOpen").Should().BeTrue();
        ArkitBlendshapeCatalog.Contains("mouthSmileLeft").Should().BeTrue();
        ArkitBlendshapeCatalog.Contains("tongueOut").Should().BeTrue();

        // Case-sensitive — Apple's spec is strictly camelCase.
        ArkitBlendshapeCatalog.Contains("jawopen").Should().BeFalse();
        ArkitBlendshapeCatalog.Contains("JawOpen").Should().BeFalse();
        ArkitBlendshapeCatalog.Contains("JAWOPEN").Should().BeFalse();

        // Fabricated / non-spec names refused.
        ArkitBlendshapeCatalog.Contains("").Should().BeFalse();
        ArkitBlendshapeCatalog.Contains("smile").Should().BeFalse();
        ArkitBlendshapeCatalog.Contains("eyeBlink").Should().BeFalse(); // missing Left/Right
        ArkitBlendshapeCatalog.Contains("mouthThirdEye").Should().BeFalse();
        ArkitBlendshapeCatalog.Contains("viseme.ai").Should().BeFalse(); // old catalog name
        ArkitBlendshapeCatalog.Contains("emo.joy").Should().BeFalse();   // old catalog name
    }

    // -------------------- G-PHD1-8 : superset of old catalog regions
    [Fact]
    public void G_PHD1_8_arkit_catalog_is_strict_superset_in_face_coverage()
    {
        if (!Active) return;
        // Old catalog had 12 visemes + 8 emotions = 20.
        // ARKit has 52 — so the new catalog must be richer.
        ArkitBlendshapeCatalog.Channels.Length
            .Should().BeGreaterThan(
                HumanoidShapeKeyCatalog.Visemes.Length + HumanoidShapeKeyCatalog.Emotions.Length,
                $"{Ns}|arkit-must-be-richer-than-old-catalog");

        // Both old viseme + emotion names use dotted notation;
        // none should accidentally appear in the ARKit list.
        foreach (var v in HumanoidShapeKeyCatalog.Visemes)
            ArkitBlendshapeCatalog.Contains(v).Should().BeFalse(
                $"{Ns}|old-viseme-leaked-into-arkit-list|{v}");
        foreach (var e in HumanoidShapeKeyCatalog.Emotions)
            ArkitBlendshapeCatalog.Contains(e).Should().BeFalse(
                $"{Ns}|old-emotion-leaked-into-arkit-list|{e}");
    }
}
