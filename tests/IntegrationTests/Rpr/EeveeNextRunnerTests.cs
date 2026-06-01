// Bharat Cinema OS - Epic I2 tests. EeveeNextRunner.
// Tests the PURE kernel (Bundle/Sign/Verify) under the charter
// suite. The LIVE Blender 5.1 path (Run) is asserted to throw
// when RUN_REAL_RENDER is off so the runner cannot silently
// substitute the stub for a real EEVEE-Next render.

using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using Xunit;

namespace IntegrationTests.Rpr;

[Trait("Phase", "Real-Rpr-I2-Runner")]
public sealed class EeveeNextRunnerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static RiggedArmatureBpyScriptReceipt SignedScript(int framesPerBeat = 4, double t = 0.6)
    {
        var tensor = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("beat-i2", t, 0.7, 0.4, 0.5, 0.6, 0.3, 0.5, 0.4),
            D, E, N);
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, "krishna"), D, E, N);
        var erm = ErmRenderSigner.Sign(
            ErmRenderSigner.Assemble(tensor, "T7KrishnaArjunaMythology", "N13Sanskrit"),
            D, E, N);
        return RiggedArmatureBpyScript.Sign(
            RiggedArmatureBpyScript.Generate(cms, erm, framesPerBeat), D, E, N);
    }

    private static IReadOnlyList<byte[]> FakeFrames(int count, byte seed = 1)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
            arr[i] = new byte[] { seed, (byte)i, 0x42, 0x99 };
        return arr;
    }

    [Fact]
    public void Bundle_signs_and_verifies_with_stub_backend()
    {
        var script = SignedScript(framesPerBeat: 4);
        var frames = FakeFrames(4);

        var unsigned = EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub);
        var signed = EeveeNextRunner.Sign(unsigned, D, E, N);

        EeveeNextRunner.Verify(signed, E, N).Should().BeTrue();
        signed.Schema.Should().Be(FrameBundleReceipt.SchemaTag);
        signed.BeatId.Should().Be("beat-i2");
        signed.EmbodimentId.Should().Be("krishna");
        signed.BackendKind.Should().Be(FrameBundleReceipt.BackendDeterministicStub);
        signed.FrameCount.Should().Be(4);
        signed.SourceScriptHashBlake2b.Should().Be(script.ScriptHashBlake2b);
    }

    [Fact]
    public void Replay_with_identical_frames_is_byte_identical()
    {
        var script = SignedScript(framesPerBeat: 4);
        var frames = FakeFrames(4);

        var a = EeveeNextRunner.Sign(EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub), D, E, N);
        var b = EeveeNextRunner.Sign(EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub), D, E, N);

        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameBytesMerkleHashBlake2b.Should().Be(b.FrameBytesMerkleHashBlake2b);
    }

    [Fact]
    public void Different_frame_bytes_change_bundle_hash()
    {
        var script = SignedScript(framesPerBeat: 4);
        var framesA = FakeFrames(4, seed: 1);
        var framesB = FakeFrames(4, seed: 2);

        var a = EeveeNextRunner.Sign(EeveeNextRunner.Bundle(script, framesA, FrameBundleReceipt.BackendDeterministicStub), D, E, N);
        var b = EeveeNextRunner.Sign(EeveeNextRunner.Bundle(script, framesB, FrameBundleReceipt.BackendDeterministicStub), D, E, N);

        a.FrameBytesMerkleHashBlake2b.Should().NotBe(b.FrameBytesMerkleHashBlake2b);
        a.BundleHashBlake2b.Should().NotBe(b.BundleHashBlake2b);
    }

    [Fact]
    public void Different_script_changes_bundle_hash_even_with_same_frames()
    {
        var scriptA = SignedScript(framesPerBeat: 4, t: 0.3);
        var scriptB = SignedScript(framesPerBeat: 4, t: 0.9);
        var frames = FakeFrames(4);

        scriptA.ScriptHashBlake2b.Should().NotBe(scriptB.ScriptHashBlake2b);
        var a = EeveeNextRunner.Sign(EeveeNextRunner.Bundle(scriptA, frames, FrameBundleReceipt.BackendDeterministicStub), D, E, N);
        var b = EeveeNextRunner.Sign(EeveeNextRunner.Bundle(scriptB, frames, FrameBundleReceipt.BackendDeterministicStub), D, E, N);

        a.BundleHashBlake2b.Should().NotBe(b.BundleHashBlake2b);
        a.SourceScriptHashBlake2b.Should().NotBe(b.SourceScriptHashBlake2b);
    }

    [Fact]
    public void Hash_tamper_breaks_verification()
    {
        var script = SignedScript(framesPerBeat: 4);
        var signed = EeveeNextRunner.Sign(
            EeveeNextRunner.Bundle(script, FakeFrames(4), FrameBundleReceipt.BackendDeterministicStub), D, E, N);
        var tampered = signed with { FrameCount = signed.FrameCount + 1 };

        EeveeNextRunner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_script_throws_with_namespace()
    {
        var script = SignedScript(framesPerBeat: 4) with { SignatureHex = "" };
        var frames = FakeFrames(4);

        var act = () => EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.runner|script-unsigned");
    }

    [Fact]
    public void Unknown_backend_kind_throws_with_namespace()
    {
        var script = SignedScript(framesPerBeat: 4);
        var frames = FakeFrames(4);

        var act = () => EeveeNextRunner.Bundle(script, frames, "raytrace-cycles");
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.runner|backend-kind-unknown*");
    }

    [Fact]
    public void Frame_count_mismatch_throws_with_namespace()
    {
        var script = SignedScript(framesPerBeat: 4);
        var frames = FakeFrames(3);

        var act = () => EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.runner|frame-count-mismatch*");
    }

    [Fact]
    public void Empty_frames_throws_with_namespace()
    {
        var script = SignedScript(framesPerBeat: 4);

        var act = () => EeveeNextRunner.Bundle(script, System.Array.Empty<byte[]>(), FrameBundleReceipt.BackendDeterministicStub);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.runner|frames-empty");
    }

    [Fact]
    public void Empty_frame_bytes_at_index_throws_with_namespace()
    {
        var script = SignedScript(framesPerBeat: 4);
        var frames = new byte[][]
        {
            new byte[] { 1, 2 }, new byte[] { 3, 4 }, System.Array.Empty<byte>(), new byte[] { 5, 6 },
        };

        var act = () => EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.runner|frame-bytes-empty|index=2");
    }

    [Fact]
    public void Live_render_gate_off_by_default_in_charter_suite()
    {
        // Charter suite never sets RUN_REAL_RENDER=1.
        EeveeNextRunner.IsLiveRenderEnabled().Should().BeFalse();
    }

    [Fact]
    public void Run_throws_with_namespace_when_gate_is_off()
    {
        // Hard guarantee: Run NEVER silently substitutes the stub
        // backend for a real EEVEE-Next render. Gate off -> throw.
        var script = SignedScript(framesPerBeat: 4);

        var act = () => EeveeNextRunner.Run(script, System.IO.Path.GetTempPath());
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.runner|live-render-gate-off*");
    }
}
