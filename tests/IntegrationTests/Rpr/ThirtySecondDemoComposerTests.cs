// Bharat Cinema OS - Epic I4 tests. ThirtySecondDemoComposer.
//
// Test class name `ThirtySecondDemoComposerTests` avoids the
// charter-filter substrings `Live`, `E2E`, `LiveService`.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using Xunit;

namespace IntegrationTests.Rpr;

[Trait("Phase", "Real-Rpr-I4-Demo")]
public sealed class ThirtySecondDemoComposerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static byte[][] RealFrames(int count, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            byte v = (byte)(0x10 + i * 0x30);
            for (int j = 0; j < len; j++) arr[i][j] = (byte)((v + j * 7) & 0xFF);
        }
        return arr;
    }

    private static FrameBundleReceipt BuildBundle(string beatId, int framesPerBeat, IReadOnlyList<byte[]> frames)
    {
        var tensor = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, 0.6, 0.7, 0.4, 0.5, 0.6, 0.3, 0.5, 0.4), D, E, N);
        var cms = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, "krishna"), D, E, N);
        var erm = ErmRenderSigner.Sign(
            ErmRenderSigner.Assemble(tensor, "T7KrishnaArjunaMythology", "N13Sanskrit"), D, E, N);
        var script = RiggedArmatureBpyScript.Sign(
            RiggedArmatureBpyScript.Generate(cms, erm, framesPerBeat), D, E, N);
        return EeveeNextRunner.Sign(
            EeveeNextRunner.Bundle(script, frames, FrameBundleReceipt.BackendDeterministicStub), D, E, N);
    }

    private static CtveDemoAuthorisationReceipt BuildAuthorisation(string beatId, IReadOnlyList<byte[]> frames)
    {
        var ens = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, 0.6, 0.8, 0.2, 0.7, 0.9, 0.1, 0.9, 0.3), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(ens, "founders-arc", "bharat-classical"), D, E, N);
        var phash = PlaceholderPHashGuard.Sign(PlaceholderPHashGuard.Inspect(beatId, frames), D, E, N);
        var motion = MotionLivenessGuard.Sign(MotionLivenessGuard.Inspect(beatId, frames), D, E, N);
        var lipsync = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect(beatId,
                new[]
                {
                    new PhonemeOnset(100, "K"),
                    new PhonemeOnset(200, "R"),
                    new PhonemeOnset(300, "I"),
                },
                new[]
                {
                    new MouthShapeSample(0, "M"),
                    new MouthShapeSample(100, "O"),
                    new MouthShapeSample(200, "A"),
                    new MouthShapeSample(300, "I"),
                }),
            D, E, N);
        var env = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(beatId, mei, frames), D, E, N);
        var score = CinematicIntegrityScorer.Sign(
            CinematicIntegrityScorer.Score(beatId, phash, motion, lipsync, env, ens, mei), D, E, N);
        return CtveDemoGate.Authorise(beatId, phash, motion, lipsync, env, score, D, E, N);
    }

    private static ThirtySecondDemoComposer.Beat BuildBeat(string beatId, int framesPerBeat)
    {
        var frames = RealFrames(framesPerBeat);
        return new ThirtySecondDemoComposer.Beat(
            BuildBundle(beatId, framesPerBeat, frames),
            BuildAuthorisation(beatId, frames));
    }

    private static IReadOnlyList<ThirtySecondDemoComposer.Beat> ThreeShortBeats() => new[]
    {
        BuildBeat("beat_i4_alpha", 5),
        BuildBeat("beat_i4_beta",  5),
        BuildBeat("beat_i4_gamma", 5),
    };

    [Fact]
    public void Composes_signs_and_signature_verifies()
    {
        var beats = ThreeShortBeats();
        var receipt = ThirtySecondDemoComposer.Compose(
            beats, D, E, N, framesPerSecond: 24, requiredSeconds: 0.1);

        ThirtySecondDemoComposer.Verify(receipt, E, N).Should().BeTrue();
        receipt.Schema.Should().Be(ThirtySecondDemoReceipt.SchemaTag);
        receipt.BeatCount.Should().Be(3);
        receipt.FramesPerSecond.Should().Be(24);
        receipt.TotalFrames.Should().Be(15);
        receipt.DurationSeconds.Should().BeApproximately(15.0 / 24.0, 1e-9);
        receipt.RequiredSeconds.Should().Be(0.1);
        receipt.Reason.Should().StartWith("cinema.i4.demo|composed|");
    }

    [Fact]
    public void Replay_with_identical_inputs_is_byte_identical()
    {
        var a = ThirtySecondDemoComposer.Compose(ThreeShortBeats(), D, E, N, 24, 0.1);
        var b = ThirtySecondDemoComposer.Compose(ThreeShortBeats(), D, E, N, 24, 0.1);

        a.BeatMerkleHashBlake2b.Should().Be(b.BeatMerkleHashBlake2b);
        a.DemoHashBlake2b.Should().Be(b.DemoHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verification_of_demo_receipt()
    {
        var receipt = ThirtySecondDemoComposer.Compose(ThreeShortBeats(), D, E, N, 24, 0.1);
        var tampered = receipt with { DurationSeconds = receipt.DurationSeconds + 10.0 };
        ThirtySecondDemoComposer.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Thirty_second_bar_at_24fps_with_three_beats_passes()
    {
        // D10 demo bar: 30 seconds at 24 fps = 720 frames.
        // Three beats x 240 frames (I1's per-beat cap) hits exactly 30.0s.
        var beats = new[]
        {
            BuildBeat("beat_i4_pad_alpha", 240),
            BuildBeat("beat_i4_pad_beta",  240),
            BuildBeat("beat_i4_pad_gamma", 240),
        };
        var receipt = ThirtySecondDemoComposer.Compose(
            beats, D, E, N, framesPerSecond: 24, requiredSeconds: 30.0);

        receipt.TotalFrames.Should().Be(720);
        receipt.DurationSeconds.Should().BeApproximately(30.0, 1e-9);
        ThirtySecondDemoComposer.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Duration_below_required_throws()
    {
        var beats = ThreeShortBeats(); // 15 frames @ 24 fps = 0.625 s
        Action act = () => ThirtySecondDemoComposer.Compose(beats, D, E, N, 24, 30.0);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|duration-below-required|*");
    }

    [Fact]
    public void Empty_beats_throws()
    {
        Action act = () => ThirtySecondDemoComposer.Compose(Array.Empty<ThirtySecondDemoComposer.Beat>(), D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|beats-empty");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(241)]
    public void Fps_out_of_range_throws(int fps)
    {
        Action act = () => ThirtySecondDemoComposer.Compose(ThreeShortBeats(), D, E, N, fps, 0.1);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|fps-out-of-range|*");
    }

    [Fact]
    public void Required_seconds_non_positive_throws()
    {
        Action act = () => ThirtySecondDemoComposer.Compose(ThreeShortBeats(), D, E, N, 24, 0.0);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|required-seconds-non-positive|*");
    }

    [Fact]
    public void Unsigned_bundle_throws()
    {
        var beats = ThreeShortBeats();
        var bad = beats[1] with { Bundle = beats[1].Bundle with { SignatureHex = "" } };
        var list = new[] { beats[0], bad, beats[2] };

        Action act = () => ThirtySecondDemoComposer.Compose(list, D, E, N, 24, 0.1);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|beat-bundle-unsigned|*");
    }

    [Fact]
    public void Unsigned_authorisation_throws()
    {
        var beats = ThreeShortBeats();
        var bad = beats[1] with { Authorisation = beats[1].Authorisation with { SignatureHex = "" } };
        var list = new[] { beats[0], bad, beats[2] };

        Action act = () => ThirtySecondDemoComposer.Compose(list, D, E, N, 24, 0.1);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|beat-authorisation-unsigned|*");
    }

    [Fact]
    public void Tampered_bundle_signature_throws()
    {
        var beats = ThreeShortBeats();
        var bad = beats[1] with { Bundle = beats[1].Bundle with { FrameCount = beats[1].Bundle.FrameCount + 1 } };
        var list = new[] { beats[0], bad, beats[2] };

        Action act = () => ThirtySecondDemoComposer.Compose(list, D, E, N, 24, 0.1);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|beat-bundle-signature-invalid|*");
    }

    [Fact]
    public void Bundle_and_authorisation_beat_mismatch_throws()
    {
        var a = BuildBeat("beat_i4_alpha", 5);
        var b = BuildBeat("beat_i4_beta", 5);
        var spliced = new ThirtySecondDemoComposer.Beat(a.Bundle, b.Authorisation);

        Action act = () => ThirtySecondDemoComposer.Compose(new[] { spliced }, D, E, N, 24, 0.1);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|beat-id-mismatch|*");
    }

    [Fact]
    public void Duplicate_beat_id_throws()
    {
        var a = BuildBeat("beat_i4_dup", 5);
        // Build a second beat with the SAME beat id; bundle/auth will
        // sign individually (different frames), composer must reject.
        var b = BuildBeat("beat_i4_dup", 6);

        Action act = () => ThirtySecondDemoComposer.Compose(new[] { a, b }, D, E, N, 24, 0.1);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|duplicate-beat-id|*");
    }

    [Fact]
    public void Stitch_throws_when_live_render_gate_off()
    {
        // Charter never sets RUN_REAL_RENDER=1; the live mp4 path
        // must throw, never silently substitute a placeholder mp4.
        var receipt = ThirtySecondDemoComposer.Compose(ThreeShortBeats(), D, E, N, 24, 0.1);
        var perBeat = new IReadOnlyList<string>[] { new[] { "f0.png" } };

        Action act = () => ThirtySecondDemoComposer.Stitch(receipt, perBeat, "demo.mp4");
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.i4.demo|live-render-gate-off|*");
    }
}
