// Bharat Cinema OS - Phase M4 - CinematicFrameRunner tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService substring).
// Proves the M4 frame-bundle surface:
//   * Bundle signs + verifies for 180 deterministic stub frames.
//   * Locked-cell axes pinned in the receipt.
//   * Cross-binds M3 script hash + M2 asset bundle hash.
//   * Replay byte-identical.
//   * Frame count below script.FramesPerBeat / below
//     MinCinemaFrames throws.
//   * Unsigned script / unknown backend / empty frame bytes
//     throw with named reasons.
//   * Run() throws live-render-gate-off when RUN_REAL_RENDER!=1.
//   * Synthetic frames pass CTVE-2 MotionLivenessGuard
//     (no frozen pairs, mean energy > floor) - DoD anchor.
//   * Resolution-not-cinema throws if script is fabricated with
//     wrong resolution.

using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Asset.V1;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using Xunit;

namespace IntegrationTests.RprCinematicRunner;

[Trait("Phase", "M4-CinematicFrameRunner")]
public sealed class CinematicFrameRunnerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Story = "T7-krishna-arjuna";
    private const string Nativity = "N1-telugu";
    private const int CinemaFrames = CinematicFrameBundleReceipt.MinCinemaFrames; // 180

    private static EnsEmotionalTensor SignedTensor(string beatId, double t = 0.6) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, t, 0.7, 0.4, 0.5, 0.6, 0.3, 0.5, 0.4),
            D, E, N);

    private static byte[] AssetBytes(byte seed, int len = 64)
    {
        var b = new byte[len];
        for (int i = 0; i < len; i++) b[i] = (byte)((seed + i * 31) & 0xFF);
        return b;
    }

    private static T7AssetBundleReceipt SignedBundle() =>
        T7AssetBundle.Bundle(new List<(string, string, byte[])>
        {
            (T7AssetEntry.KindKrishna,     "assets/T7_N1_F1/krishna.glb",       AssetBytes(0x11)),
            (T7AssetEntry.KindArjuna,      "assets/T7_N1_F1/arjuna.glb",        AssetBytes(0x22)),
            (T7AssetEntry.KindKurukshetra, "assets/T7_N1_F1/kurukshetra.blend", AssetBytes(0x33)),
        }, D, E, N);

    private static CinematicSceneBpyScriptReceipt SignedScript(int framesPerBeat = CinemaFrames)
    {
        var tensor = SignedTensor("beat-m4");
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, "krishna"), D, E, N);
        var erm = ErmRenderSigner.Sign(ErmRenderSigner.Assemble(tensor, Story, Nativity), D, E, N);
        var draft = CinematicSceneBpyScript.Generate(cms, erm, SignedBundle(), framesPerBeat);
        return CinematicSceneBpyScript.Sign(draft, D, E, N);
    }

    /// <summary>
    /// Uniform-length, monotonically-varying frame bytes. Each
    /// frame differs from its neighbours (energy = 1.0) so the
    /// sequence passes CTVE-2 MotionLivenessGuard. Same length
    /// across all frames is required by MotionLivenessGuard.
    /// </summary>
    private static IReadOnlyList<byte[]> DeterministicFrames(int count, int len = 256)
    {
        var list = new List<byte[]>(count);
        for (int i = 0; i < count; i++)
        {
            var b = new byte[len];
            for (int j = 0; j < len; j++) b[j] = (byte)((i * 17 + j * 31) & 0xFF);
            list.Add(b);
        }
        return list;
    }

    [Fact]
    public void Bundle_signs_and_verifies()
    {
        var script = SignedScript();
        var frames = DeterministicFrames(CinemaFrames);

        var draft = CinematicFrameRunner.Bundle(script, frames, CinematicFrameBundleReceipt.BackendDeterministicStub);
        var signed = CinematicFrameRunner.Sign(draft, D, E, N);

        CinematicFrameRunner.Verify(signed, E, N).Should().BeTrue();
        signed.Schema.Should().Be(CinematicFrameBundleReceipt.SchemaTag);
        signed.BeatId.Should().Be("beat-m4");
        signed.EmbodimentId.Should().Be("krishna");
        signed.BackendKind.Should().Be(CinematicFrameBundleReceipt.BackendDeterministicStub);
        signed.FrameCount.Should().Be(CinemaFrames);
        signed.ResolutionX.Should().Be(1920);
        signed.ResolutionY.Should().Be(1080);
        signed.StoryAxisTag.Should().Be(Story);
        signed.NativityAxisTag.Should().Be(Nativity);
        signed.FormatAxisTag.Should().Be(T7AssetBundleReceipt.BundleFormatAxisTag);
        signed.SourceScriptHashBlake2b.Should().Be(script.ScriptHashBlake2b);
        signed.SourceAssetBundleHashBlake2b.Should().Be(script.SourceAssetBundleHashBlake2b);
        signed.Reason.Should().StartWith("cinema.rpr.cinematic-runner|bundled|");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var script = SignedScript();
        var f1 = DeterministicFrames(CinemaFrames);
        var f2 = DeterministicFrames(CinemaFrames);

        var a = CinematicFrameRunner.Sign(
            CinematicFrameRunner.Bundle(script, f1, CinematicFrameBundleReceipt.BackendDeterministicStub), D, E, N);
        var b = CinematicFrameRunner.Sign(
            CinematicFrameRunner.Bundle(script, f2, CinematicFrameBundleReceipt.BackendDeterministicStub), D, E, N);

        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.FrameBytesMerkleHashBlake2b.Should().Be(b.FrameBytesMerkleHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verify()
    {
        var script = SignedScript();
        var signed = CinematicFrameRunner.Sign(
            CinematicFrameRunner.Bundle(script, DeterministicFrames(CinemaFrames), CinematicFrameBundleReceipt.BackendDeterministicStub),
            D, E, N);
        var tampered = signed with { FrameBytesMerkleHashBlake2b = new string('0', signed.FrameBytesMerkleHashBlake2b.Length) };
        CinematicFrameRunner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Frame_count_below_script_frames_per_beat_throws()
    {
        var script = SignedScript(framesPerBeat: CinemaFrames);
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicFrameRunner.Bundle(script, DeterministicFrames(CinemaFrames - 1),
                CinematicFrameBundleReceipt.BackendDeterministicStub));
        ex.Message.Should().Contain("cinema.rpr.cinematic-runner|frame-count-mismatch");
    }

    [Fact]
    public void Frame_count_below_cinema_floor_throws_when_script_frames_match()
    {
        // Script with framesPerBeat=179 is allowed at the M3 layer
        // (M3 only bounds [1,240]); the M4 cinema-floor gate is what
        // rejects sub-cinematic outputs.
        var script = SignedScript(framesPerBeat: CinemaFrames - 1);
        var frames = DeterministicFrames(CinemaFrames - 1);
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicFrameRunner.Bundle(script, frames,
                CinematicFrameBundleReceipt.BackendDeterministicStub));
        ex.Message.Should().Contain("cinema.rpr.cinematic-runner|frame-count-below-cinema-floor");
    }

    [Fact]
    public void Unsigned_script_throws()
    {
        var signed = SignedScript();
        var unsigned = signed with { ScriptHashBlake2b = "", SignatureHex = "" };
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicFrameRunner.Bundle(unsigned, DeterministicFrames(CinemaFrames),
                CinematicFrameBundleReceipt.BackendDeterministicStub));
        ex.Message.Should().Contain("cinema.rpr.cinematic-runner|script-unsigned");
    }

    [Fact]
    public void Unknown_backend_throws()
    {
        var script = SignedScript();
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicFrameRunner.Bundle(script, DeterministicFrames(CinemaFrames), "raytracer-xyz"));
        ex.Message.Should().Contain("cinema.rpr.cinematic-runner|backend-kind-unknown");
    }

    [Fact]
    public void Empty_frame_bytes_throws()
    {
        var script = SignedScript();
        var frames = new List<byte[]>(DeterministicFrames(CinemaFrames));
        frames[42] = System.Array.Empty<byte>();
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicFrameRunner.Bundle(script, frames, CinematicFrameBundleReceipt.BackendDeterministicStub));
        ex.Message.Should().Contain("cinema.rpr.cinematic-runner|frame-bytes-empty|index=42");
    }

    [Fact]
    public void Resolution_not_cinema_throws()
    {
        var signed = SignedScript();
        // Forge a script with wrong resolution (record-with).
        var forged = signed with { ResolutionX = 1280, ResolutionY = 720 };
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicFrameRunner.Bundle(forged, DeterministicFrames(CinemaFrames),
                CinematicFrameBundleReceipt.BackendDeterministicStub));
        ex.Message.Should().Contain("cinema.rpr.cinematic-runner|resolution-not-cinema");
    }

    [Fact]
    public void Run_throws_when_real_render_gate_disabled()
    {
        // Charter suite never sets RUN_REAL_RENDER=1.
        CinematicFrameRunner.IsLiveRenderEnabled().Should().BeFalse();
        var script = SignedScript();
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicFrameRunner.Run(script, assetRoot: System.IO.Path.GetTempPath(), outDir: System.IO.Path.GetTempPath()));
        ex.Message.Should().Contain("cinema.rpr.cinematic-runner|live-render-gate-off");
    }

    [Fact]
    public void Frames_pass_CTVE_2_motion_animation_guard()
    {
        var frames = DeterministicFrames(CinemaFrames);

        var draft = MotionLivenessGuard.Inspect(beatId: "beat-m4", frameBytes: frames);
        var signed = MotionLivenessGuard.Sign(draft, D, E, N);

        signed.Pass.Should().BeTrue();
        signed.RepeatedPairCount.Should().Be(0);
        signed.MeanPairEnergy.Should().BeGreaterThan(MotionLivenessReceipt.DefaultLivenessFloor);
        MotionLivenessGuard.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Bundle_cross_binds_script_and_asset_bundle()
    {
        var script = SignedScript();
        var signed = CinematicFrameRunner.Sign(
            CinematicFrameRunner.Bundle(script, DeterministicFrames(CinemaFrames),
                CinematicFrameBundleReceipt.BackendDeterministicStub),
            D, E, N);

        signed.SourceScriptHashBlake2b.Should().Be(script.ScriptHashBlake2b).And.NotBeNullOrEmpty();
        signed.SourceAssetBundleHashBlake2b.Should().Be(script.SourceAssetBundleHashBlake2b).And.NotBeNullOrEmpty();
    }

    [Fact]
    public void Different_frames_produce_different_merkle()
    {
        var script = SignedScript();
        var f1 = DeterministicFrames(CinemaFrames);
        var f2List = new List<byte[]>(f1);
        // Mutate one frame's bytes.
        var alt = new byte[f2List[5].Length];
        for (int j = 0; j < alt.Length; j++) alt[j] = (byte)((j * 99 + 7) & 0xFF);
        f2List[5] = alt;

        var b1 = CinematicFrameRunner.Sign(
            CinematicFrameRunner.Bundle(script, f1, CinematicFrameBundleReceipt.BackendDeterministicStub), D, E, N);
        var b2 = CinematicFrameRunner.Sign(
            CinematicFrameRunner.Bundle(script, f2List, CinematicFrameBundleReceipt.BackendDeterministicStub), D, E, N);

        b1.FrameBytesMerkleHashBlake2b.Should().NotBe(b2.FrameBytesMerkleHashBlake2b);
        b1.BundleHashBlake2b.Should().NotBe(b2.BundleHashBlake2b);
    }
}
