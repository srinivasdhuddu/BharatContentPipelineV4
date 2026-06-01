// Phase A2 (REAL_CINEMA_OS_LOCK_PLAN) — Character rig + action primitives gate.
//
// Proves:
//   1. All 5 primitives (Idle, Walk, GestureWave, GesturePoint, LipSync)
//      produce signed, verifiable ActionClips under the charter triple.
//   2. Re-running any primitive with the same inputs is byte-equal.
//   3. Walk cycle is phase-locked (frameCount = N * cycleFrames → final
//      and first frame share identical bone state, modulo seam frames).
//   4. ActionComposer Compose() with smoothstep fade produces a signed
//      Composed clip whose frame count == a + b - fade.
//   5. Tamper resistance — flipping a single bone's milli-degree breaks Verify.
//   6. Wire-through to A1: ActionScriptEmitter bytes → BlenderRunner →
//      signed RenderedArtifact under the same charter triple.

using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Runtime.Action.V1;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using Xunit;

namespace IntegrationTests.Runtime.ActionV1;

[Trait("Phase", "Runtime-Action-A2")]
public sealed class ActionPrimitivesTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string JobId = "job_phase_a2_action_test";
    private const string FixedUtcIso = "2026-05-12T12:00:00Z";

    private static readonly Rig Rig = DefaultBipedRig.Build();

    [Fact]
    public void Rig_Has_Seventeen_Bones_With_Unique_Names()
    {
        Rig.Name.Should().Be(DefaultBipedRig.RigName);
        Rig.Bones.Length.Should().Be(17);
        Rig.Bones.Select(b => b.Name).Distinct().Should().HaveCount(17);
        Rig.Bones.Should().Contain(b => b.Name == "root" && b.ParentName == "");
        Rig.Bones.Should().Contain(b => b.Name == "jaw");
    }

    [Fact]
    public void Idle_Produces_Signed_Verifiable_Clip()
    {
        var clip = ActionPrimitives.Idle(JobId, "idle-1", Rig, frameCount: 48, D, E, N);
        clip.Schema.Should().Be(ActionClip.SchemaTag);
        clip.Kind.Should().Be(ActionKind.Idle);
        clip.FrameCount.Should().Be(48);
        clip.Frames.Length.Should().Be(48);
        clip.ClipHashBlake2b.Should().HaveLength(64);
        clip.SignatureHex.Should().NotBeNullOrWhiteSpace();
        ActionClipSigner.Verify(clip, E, N).Should().BeTrue();
        clip.DurationMillis.Should().Be(2000);
    }

    [Fact]
    public void Walk_Is_Phase_Locked_And_Deterministic_On_Replay()
    {
        var a = ActionPrimitives.Walk(JobId, "walk-1", Rig, frameCount: 48, D, E, N);
        var b = ActionPrimitives.Walk(JobId, "walk-1", Rig, frameCount: 48, D, E, N);

        a.ClipHashBlake2b.Should().Be(b.ClipHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);

        // 48 frames = exactly 2 full 24-frame cycles → frame 0 and frame 24
        // share identical bone state.
        var f0 = a.Frames[0].BoneFrames;
        var f24 = a.Frames[24].BoneFrames;
        f0.Length.Should().Be(f24.Length);
        for (int i = 0; i < f0.Length; i++)
        {
            f0[i].RotationXMilliDeg.Should().Be(f24[i].RotationXMilliDeg);
            f0[i].RotationZMilliDeg.Should().Be(f24[i].RotationZMilliDeg);
        }
    }

    [Fact]
    public void GestureWave_And_GesturePoint_Both_Sign_Independently()
    {
        var wave = ActionPrimitives.GestureWave(JobId, "wave-1", Rig, frameCount: 24, D, E, N);
        var point = ActionPrimitives.GesturePoint(JobId, "point-1", Rig, frameCount: 24, D, E, N);
        wave.Kind.Should().Be(ActionKind.GestureWave);
        point.Kind.Should().Be(ActionKind.GesturePoint);
        ActionClipSigner.Verify(wave, E, N).Should().BeTrue();
        ActionClipSigner.Verify(point, E, N).Should().BeTrue();
        wave.ClipHashBlake2b.Should().NotBe(point.ClipHashBlake2b);
    }

    [Fact]
    public void LipSync_With_Synthetic_Envelope_Drives_Jaw_Only()
    {
        var env = ActionPrimitives.SyntheticEnvelope(frameCount: 24, beatsPerSecond: 3);
        env.Length.Should().Be(24);
        var clip = ActionPrimitives.LipSync(JobId, "lipsync-1", Rig, env, D, E, N);
        ActionClipSigner.Verify(clip, E, N).Should().BeTrue();
        // Every frame: every non-jaw bone is at rest, jaw rotation X is non-positive.
        foreach (var f in clip.Frames)
        {
            foreach (var bf in f.BoneFrames)
            {
                if (bf.BoneName == "jaw")
                {
                    bf.RotationXMilliDeg.Should().BeLessThanOrEqualTo(0);
                }
                else
                {
                    bf.TranslationXMm.Should().Be(0);
                    bf.TranslationYMm.Should().Be(0);
                    bf.TranslationZMm.Should().Be(0);
                    bf.RotationXMilliDeg.Should().Be(0);
                    bf.RotationYMilliDeg.Should().Be(0);
                    bf.RotationZMilliDeg.Should().Be(0);
                }
            }
        }
    }

    [Fact]
    public void Compose_Smoothstep_Produces_Signed_Clip_With_Expected_Length()
    {
        var idle = ActionPrimitives.Idle(JobId, "idle-c", Rig, frameCount: 24, D, E, N);
        var walk = ActionPrimitives.Walk(JobId, "walk-c", Rig, frameCount: 48, D, E, N);
        var composed = ActionComposer.Compose(JobId, "idle-then-walk", idle, walk, fadeFrames: 8, D, E, N);

        composed.Kind.Should().Be(ActionKind.Composed);
        composed.FrameCount.Should().Be(24 + 48 - 8);
        composed.Frames.Length.Should().Be(composed.FrameCount);
        composed.Frames.Select(f => f.FrameIndex).Should().BeEquivalentTo(Enumerable.Range(0, composed.FrameCount));
        ActionClipSigner.Verify(composed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Compose_Refuses_Rig_Mismatch()
    {
        var idle = ActionPrimitives.Idle(JobId, "idle-x", Rig, frameCount: 12, D, E, N);
        // Build an alternate rig that DOES exist and run a primitive — but we tamper the RigName by re-creating.
        var altRig = new Rig("alt-rig", Rig.Bones);
        var idleAlt = ActionPrimitives.Idle(JobId, "idle-y", altRig, frameCount: 12, D, E, N);
        Action act = () => ActionComposer.Compose(JobId, "bad", idle, idleAlt, fadeFrames: 4, D, E, N);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("*rig-mismatch*");
    }

    [Fact]
    public void Tampered_Bone_Rotation_Breaks_Verify()
    {
        var clip = ActionPrimitives.Walk(JobId, "walk-tamper", Rig, frameCount: 24, D, E, N);
        var firstFrame = clip.Frames[0];
        var tamperedBones = firstFrame.BoneFrames.SetItem(0, firstFrame.BoneFrames[0] with { RotationZMilliDeg = 12345 });
        var tamperedFrames = clip.Frames.SetItem(0, firstFrame with { BoneFrames = tamperedBones });
        var tampered = clip with { Frames = tamperedFrames };
        ActionClipSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_FrameCount_Breaks_Verify()
    {
        var clip = ActionPrimitives.Idle(JobId, "idle-tc", Rig, frameCount: 24, D, E, N);
        var tampered = clip with { FrameCount = 25 };
        ActionClipSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Signer_Refuses_Non_Sequential_FrameIndex()
    {
        var clip = ActionPrimitives.Idle(JobId, "idle-fi", Rig, frameCount: 4, D, E, N);
        var bad = clip.Frames.SetItem(2, clip.Frames[2] with { FrameIndex = 99 });
        var unsigned = clip with { Frames = bad, ClipHashBlake2b = "", SignatureHex = "" };
        Action act = () => ActionClipSigner.Sign(unsigned, D, E, N);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("*frame-index-out-of-sequence*");
    }

    [Fact]
    public void Script_Emitter_Carries_BcpOutputFrame_Marker_And_All_Bones()
    {
        var walk = ActionPrimitives.Walk(JobId, "walk-emit", Rig, frameCount: 24, D, E, N);
        var bytes = ActionScriptEmitter.Emit(walk, Rig);
        var py = System.Text.Encoding.UTF8.GetString(bytes);

        py.Should().Contain("BCP_OUTPUT_FRAME");
        py.Should().Contain("BCP_ACTION_FRAME");
        py.Should().Contain("bpy.ops.render.render(write_still=True)");
        py.Should().Contain("RIG_BONES = [");
        py.Should().Contain("ACTION_FRAMES = [");
        py.Should().Contain("write_frame_if_requested()");
        foreach (var b in Rig.Bones)
            py.Should().Contain($"\"{b.Name}\"");
    }

    [Fact]
    public void Script_Bytes_Flow_End_To_End_Through_BlenderRunner()
    {
        var walk = ActionPrimitives.Walk(JobId, "walk-e2e", Rig, frameCount: 24, D, E, N);
        var bytes = ActionScriptEmitter.Emit(walk, Rig);

        var artifact = BlenderRunner.Render(JobId, bytes, FixedUtcIso, D, E, N);
        artifact.ScriptHashBlake2b.Should().Be(ActionScriptEmitter.Hash(bytes));
        artifact.Status.Should().Match(s =>
            s == RenderedArtifactStatus.RenderedByBlender45 ||
            s == RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder);
        RenderedArtifactSigner.Verify(artifact, E, N).Should().BeTrue();
    }

    [Fact]
    public void Re_Emit_From_Same_Inputs_Is_Byte_Equal()
    {
        var clip1 = ActionPrimitives.Walk(JobId, "walk-rep", Rig, frameCount: 36, D, E, N);
        var clip2 = ActionPrimitives.Walk(JobId, "walk-rep", Rig, frameCount: 36, D, E, N);
        var bytes1 = ActionScriptEmitter.Emit(clip1, Rig);
        var bytes2 = ActionScriptEmitter.Emit(clip2, Rig);
        bytes1.Should().Equal(bytes2);
        ActionScriptEmitter.Hash(bytes1).Should().Be(ActionScriptEmitter.Hash(bytes2));
    }
}
