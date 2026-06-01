// Bharat Cinema OS · Tier 6.1 · Stream03 PerformanceBundle lock gate.
//
// Env: RUN_TIER6_1_PERFORMANCE_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.CharacterKit.V1;
using SharedLibrary.Intelligence.Lipsync.V1;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.Tier61PerformanceLockGate;

public sealed class Tier61PerformanceBundleLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_1_PERFORMANCE_LOCK") == "1";

    private static string Hex64Of(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static SharedLibrary.Intelligence.CharacterKit.V1.CharacterKit MakeKit(string id = "krishna")
    {
        var rig   = Hex64Of("rig:" + id);
        var mesh  = Hex64Of("mesh:" + id);
        var blend = Hex64Of("blend:" + id);
        var voice = Hex64Of("voice:" + id);
        var verbs = new[] { "walk", "speak", "smile" };
        var overlays = new Dictionary<LanguageNativityLane, string>
        {
            [LanguageNativityLane.Lane01] = Hex64Of("ovl:hi:" + id),
            [LanguageNativityLane.Lane02] = Hex64Of("ovl:te:" + id),
        };
        return CharacterKitSigner.Mint(id, rig, mesh, blend, voice, verbs, overlays, D, E, N);
    }

    private static MultilingualLipsyncSchedule MakeLipsync(long beatIndex = 0)
    {
        var events = new List<LipsyncEvent>
        {
            new(0,    250, VisemeId.V01, (int)VisemeId.V01),
            new(250,  250, VisemeId.V02, (int)VisemeId.V02),
            new(500,  500, VisemeId.V03, (int)VisemeId.V03),
        };
        return MultilingualLipsyncScheduleSigner.Mint(beatIndex, Hex64Of("text"), events, D, E, N);
    }

    private static BodyPoseTrack MakePose(string identityHex, long beatIndex = 0, long lastTime = 1000)
    {
        var keys = new List<BodyPoseKeyframe>
        {
            new(0,        BodyPoseChannel.SpineTilt,    (int)BodyPoseChannel.SpineTilt,    0.10),
            new(0,        BodyPoseChannel.HeadRotation, (int)BodyPoseChannel.HeadRotation, 0.05),
            new(500,      BodyPoseChannel.SpineTilt,    (int)BodyPoseChannel.SpineTilt,    0.40),
            new(lastTime, BodyPoseChannel.SpineTilt,    (int)BodyPoseChannel.SpineTilt,    0.20),
        };
        return BodyPoseTrackSigner.Mint(identityHex, beatIndex, keys, D, E, N);
    }

    // ---- ungated structural pins ----

    [Fact] public void Schemas_Pinned()
    {
        BodyPoseTrack    .SchemaTag.Should().Be("cinema.performance.pose.track.v1");
        PerformanceBundle.SchemaTag.Should().Be("cinema.performance.bundle.v1");
        BodyPoseTrack    .ChannelCount.Should().Be(12);
        BodyPoseTrack    .MinKeyframeCount.Should().Be(2);
        PerformanceBundle.MinReasonTraceCount.Should().Be(3);
        PerformanceBundle.DurationToleranceMs.Should().Be(100);
    }

    [Fact] public void Namespaces_Pinned()
    {
        BodyPoseTrackSigner    .Ns.Should().Be("cinema.performance.pose.track");
        PerformanceBundleSigner.Ns.Should().Be("cinema.performance.bundle");
    }

    [Fact] public void BodyPoseChannel_Enum_Contiguous()
    {
        Enum.GetValues<BodyPoseChannel>().Select(v => (int)v).OrderBy(x => x)
            .Should().Equal(Enumerable.Range(1, 12));
    }

    // ---- env-gated ----

    [Fact] public void PoseTrack_Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var kit = MakeKit();
        var pose = MakePose(kit.IdentityHashBlake2bHex);
        BodyPoseTrackSigner.Verify(pose, E, N).Should().BeTrue();
        pose.TotalDurationMs.Should().Be(1000);
    }

    [Fact] public void PoseTrack_Sorts_Canonically()
    {
        if (!Active) return;
        var kit = MakeKit();
        var unsorted = new List<BodyPoseKeyframe>
        {
            new(500, BodyPoseChannel.SpineTilt,    (int)BodyPoseChannel.SpineTilt,    0.4),
            new(0,   BodyPoseChannel.HeadRotation, (int)BodyPoseChannel.HeadRotation, 0.1),
            new(0,   BodyPoseChannel.SpineTilt,    (int)BodyPoseChannel.SpineTilt,    0.0),
        };
        var t = BodyPoseTrackSigner.Mint(kit.IdentityHashBlake2bHex, 0, unsorted, D, E, N);
        t.Keyframes[0].TimeMs.Should().Be(0);
        t.Keyframes[0].ChannelOrdinal.Should().Be((int)BodyPoseChannel.SpineTilt);
        t.Keyframes[1].TimeMs.Should().Be(0);
        t.Keyframes[1].ChannelOrdinal.Should().Be((int)BodyPoseChannel.HeadRotation);
    }

    [Fact] public void PoseTrack_Duplicate_Refused()
    {
        if (!Active) return;
        var kit = MakeKit();
        var dup = new List<BodyPoseKeyframe>
        {
            new(0, BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 0.1),
            new(0, BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 0.2),
        };
        Action act = () => BodyPoseTrackSigner.Mint(kit.IdentityHashBlake2bHex, 0, dup, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*duplicate-key*");
    }

    [Fact] public void PoseTrack_Value_OOR_Refused()
    {
        if (!Active) return;
        var kit = MakeKit();
        var bad = new List<BodyPoseKeyframe>
        {
            new(0,   BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 0.0),
            new(100, BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 1.5),
        };
        Action act = () => BodyPoseTrackSigner.Mint(kit.IdentityHashBlake2bHex, 0, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*value-oor*");
    }

    [Fact] public void PoseTrack_Channel_Ordinal_Mismatch_Refused()
    {
        if (!Active) return;
        var kit = MakeKit();
        var bad = new List<BodyPoseKeyframe>
        {
            new(0,   BodyPoseChannel.SpineTilt, 99, 0.0),
            new(100, BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 0.5),
        };
        Action act = () => BodyPoseTrackSigner.Mint(kit.IdentityHashBlake2bHex, 0, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*channel-ordinal-mismatch*");
    }

    [Fact] public void PoseTrack_Less_Than_Min_Refused()
    {
        if (!Active) return;
        var kit = MakeKit();
        var solo = new List<BodyPoseKeyframe> { new(0, BodyPoseChannel.SpineTilt, (int)BodyPoseChannel.SpineTilt, 0.0) };
        Action act = () => BodyPoseTrackSigner.Mint(kit.IdentityHashBlake2bHex, 0, solo, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*keyframe-count*");
    }

    [Fact] public void Bundle_Assemble_Verify_RoundTrip()
    {
        if (!Active) return;
        var kit  = MakeKit();
        var ls   = MakeLipsync(beatIndex: 0);
        var pose = MakePose(kit.IdentityHashBlake2bHex, beatIndex: 0, lastTime: ls.TotalDurationMs);
        var b = PerformanceBundleSigner.Assemble("beat-001", kit, ls, pose, D, E, N);
        PerformanceBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.CharacterIdentityHashHex.Should().Be(kit.IdentityHashBlake2bHex);
        b.LipsyncScheduleContentIdHex.Should().Be(ls.ContentIdBlake2bHex);
        b.PoseTrackHashHex.Should().Be(pose.TrackHashBlake2bHex);
    }

    [Fact] public void Bundle_Refuses_Identity_Mismatch()
    {
        if (!Active) return;
        var kitA = MakeKit("krishna");
        var kitB = MakeKit("arjuna");
        var ls   = MakeLipsync(0);
        var poseForB = MakePose(kitB.IdentityHashBlake2bHex, beatIndex: 0, lastTime: ls.TotalDurationMs);
        Action act = () => PerformanceBundleSigner.Assemble("beat-001", kitA, ls, poseForB, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*pose-identity-mismatch*");
    }

    [Fact] public void Bundle_Refuses_Beat_Index_Mismatch()
    {
        if (!Active) return;
        var kit  = MakeKit();
        var ls   = MakeLipsync(beatIndex: 5);
        var pose = MakePose(kit.IdentityHashBlake2bHex, beatIndex: 0, lastTime: ls.TotalDurationMs);
        Action act = () => PerformanceBundleSigner.Assemble("beat-x", kit, ls, pose, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beat-index-mismatch*");
    }

    [Fact] public void Bundle_Refuses_Duration_Drift_Beyond_Tolerance()
    {
        if (!Active) return;
        var kit  = MakeKit();
        var ls   = MakeLipsync(0);  // total 1000ms
        var pose = MakePose(kit.IdentityHashBlake2bHex, 0, lastTime: ls.TotalDurationMs + 500);
        Action act = () => PerformanceBundleSigner.Assemble("beat", kit, ls, pose, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*duration-drift*");
    }

    [Fact] public void Bundle_Allows_Drift_Within_Tolerance()
    {
        if (!Active) return;
        var kit  = MakeKit();
        var ls   = MakeLipsync(0);  // 1000ms
        var pose = MakePose(kit.IdentityHashBlake2bHex, 0, lastTime: ls.TotalDurationMs + 50);
        var b = PerformanceBundleSigner.Assemble("beat", kit, ls, pose, D, E, N);
        PerformanceBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.TotalDurationMs.Should().Be(ls.TotalDurationMs + 50);
    }

    [Fact] public void Bundle_Refuses_Unverified_Pose()
    {
        if (!Active) return;
        var kit  = MakeKit();
        var ls   = MakeLipsync(0);
        var pose = MakePose(kit.IdentityHashBlake2bHex, 0, lastTime: ls.TotalDurationMs);
        var badPose = pose with { TotalDurationMs = 999_999 };
        Action act = () => PerformanceBundleSigner.Assemble("beat", kit, ls, badPose, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*pose-unverified*");
    }

    [Fact] public void Bundle_Tamper_Identity_BreaksVerify()
    {
        if (!Active) return;
        var kit  = MakeKit();
        var ls   = MakeLipsync(0);
        var pose = MakePose(kit.IdentityHashBlake2bHex, 0, lastTime: ls.TotalDurationMs);
        var b = PerformanceBundleSigner.Assemble("beat", kit, ls, pose, D, E, N);
        var forged = b with { CharacterIdentityHashHex = new string('A', 64) };
        PerformanceBundleSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Replay_Deterministic_50()
    {
        if (!Active) return;
        var kit  = MakeKit();
        var ls   = MakeLipsync(0);
        var pose = MakePose(kit.IdentityHashBlake2bHex, 0, lastTime: ls.TotalDurationMs);
        var first = PerformanceBundleSigner.Assemble("beat", kit, ls, pose, D, E, N);
        for (int i = 0; i < 50; i++)
        {
            var b = PerformanceBundleSigner.Assemble("beat", kit, ls, pose, D, E, N);
            b.BundleHashBlake2bHex.Should().Be(first.BundleHashBlake2bHex);
        }
    }

    [Fact] public void Identity_Invariant_Across_Lane_Overlay_Swap_Bundles_Stay_Bindable()
    {
        if (!Active) return;
        // Tier 4.5 invariance: overlay subset does NOT change IdentityHash.
        // Performance bundle must therefore bind cleanly whether kit was
        // assembled with one lane or another.
        var rig   = Hex64Of("rig:krishna");
        var mesh  = Hex64Of("mesh:krishna");
        var blend = Hex64Of("blend:krishna");
        var voice = Hex64Of("voice:krishna");
        var verbs = new[] { "walk", "speak", "smile" };
        var kitA = CharacterKitSigner.Mint("krishna", rig, mesh, blend, voice, verbs,
            new Dictionary<LanguageNativityLane, string> { [LanguageNativityLane.Lane01] = Hex64Of("a") }, D, E, N);
        var kitB = CharacterKitSigner.Mint("krishna", rig, mesh, blend, voice, verbs,
            new Dictionary<LanguageNativityLane, string> { [LanguageNativityLane.Lane02] = Hex64Of("b") }, D, E, N);
        kitA.IdentityHashBlake2bHex.Should().Be(kitB.IdentityHashBlake2bHex);
        var ls   = MakeLipsync(0);
        var pose = MakePose(kitA.IdentityHashBlake2bHex, 0, lastTime: ls.TotalDurationMs);
        var bA = PerformanceBundleSigner.Assemble("beat", kitA, ls, pose, D, E, N);
        var bB = PerformanceBundleSigner.Assemble("beat", kitB, ls, pose, D, E, N);
        bA.CharacterIdentityHashHex.Should().Be(bB.CharacterIdentityHashHex);
        bA.KitHashHex.Should().NotBe(bB.KitHashHex, "kit hash includes overlays so it MUST differ");
    }
}
