// Bharat Cinema OS - Epic CTVE-5 tests. CinematicIntegrityScorer.
//
// Test class name `CinematicIntegrityScorerTests` deliberately
// avoids the charter-filter substrings `Live`, `E2E`,
// `LiveService` (see CTVE-2 charter-filter naming hazard).

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using Xunit;

namespace IntegrationTests.Ctve;

[Trait("Phase", "Ctve-5-CinematicIntegrityScorer")]
public sealed class CinematicIntegrityScorerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_ctve5";

    private static IReadOnlyList<byte[]> ReactiveFrames(int count = 5, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            // bytes walk 0x10,0x40,0x70,0xA0,0xD0 -> mean luminance differs each frame.
            // Also every-byte-changes-frame-to-frame so motion mean energy is high.
            byte v = (byte)(0x10 + i * 0x30);
            for (int j = 0; j < len; j++) arr[i][j] = (byte)((v + j * 7) & 0xFF);
        }
        return arr;
    }

    private static IReadOnlyList<PhonemeOnset> AlignedPhonemes() => new[]
    {
        new PhonemeOnset(100, "K"),
        new PhonemeOnset(200, "R"),
        new PhonemeOnset(300, "I"),
    };

    private static IReadOnlyList<MouthShapeSample> AlignedMouthShapes() => new[]
    {
        new MouthShapeSample(0, "M"),
        new MouthShapeSample(100, "O"),
        new MouthShapeSample(200, "A"),
        new MouthShapeSample(300, "I"),
    };

    private static EnsEmotionalTensor SignedTensor(string beat = Beat) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat, tension: 0.6, divinity: 0.8, grief: 0.2,
                intimacy: 0.7, awe: 0.9, fear: 0.1, hope: 0.9, warPressure: 0.3),
            D, E, N);

    private static EnsEmotionalTensor SignedLowTensor(string beat = Beat) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat, tension: 0.0, divinity: 0.0, grief: 0.0,
                intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 0.0, warPressure: 0.0),
            D, E, N);

    private static MeiEnvironmentReceipt SignedMei(EnsEmotionalTensor t) =>
        MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(t, "founders-arc", "bharat-classical"),
            D, E, N);

    private static (PHashGuardReceipt phash,
                    MotionLivenessReceipt motion,
                    LipsyncTruthReceipt lipsync,
                    EnvironmentReactivityReceipt env,
                    EnsEmotionalTensor ens,
                    MeiEnvironmentReceipt mei)
        BuildSignedInputs(EnsEmotionalTensor? tensor = null,
                          IReadOnlyList<PhonemeOnset>? phonemes = null,
                          IReadOnlyList<MouthShapeSample>? mouthShapes = null,
                          IReadOnlyList<byte[]>? frames = null)
    {
        var ens = tensor ?? SignedTensor();
        var mei = SignedMei(ens);
        var f = frames ?? ReactiveFrames();

        // PHash with DEFAULT registry. ReactiveFrames bytes don't match
        // any fixture (Phase-F placeholder / solid-black/white/mid), so
        // min Hamming distance comfortably exceeds the threshold.
        var phashDraft = PlaceholderPHashGuard.Inspect(Beat, f);
        var phash = PlaceholderPHashGuard.Sign(phashDraft, D, E, N);

        var motion = MotionLivenessGuard.Sign(
            MotionLivenessGuard.Inspect(Beat, f), D, E, N);

        var lipsync = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect(Beat, phonemes ?? AlignedPhonemes(), mouthShapes ?? AlignedMouthShapes()),
            D, E, N);

        var env = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(Beat, mei, f), D, E, N);

        return (phash, motion, lipsync, env, ens, mei);
    }

    [Fact]
    public void Healthy_pipeline_passes_and_signature_verifies()
    {
        var x = BuildSignedInputs();
        var draft = CinematicIntegrityScorer.Score(Beat, x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei);
        var signed = CinematicIntegrityScorer.Sign(draft, D, E, N);

        signed.Pass.Should().BeTrue();
        signed.FailedAxis.Should().BeEmpty();
        signed.Schema.Should().Be(CinematicIntegrityScoreReceipt.SchemaTag);
        signed.BeatId.Should().Be(Beat);
        signed.RuntimeIntegrity.Should().Be(1.0);
        signed.NativityIntegrity.Should().Be(1.0);
        signed.Aggregate.Should().BeGreaterThan(CinematicIntegrityScoreReceipt.DefaultIntegrityFloor);
        signed.PHashGuardHashBlake2b.Should().Be(x.phash.GuardHashBlake2b);
        signed.MotionGuardHashBlake2b.Should().Be(x.motion.GuardHashBlake2b);
        signed.LipsyncGuardHashBlake2b.Should().Be(x.lipsync.GuardHashBlake2b);
        signed.EnvironmentGuardHashBlake2b.Should().Be(x.env.GuardHashBlake2b);
        signed.EnsTensorHashBlake2b.Should().Be(x.ens.TensorHashBlake2b);
        signed.MeiEnvironmentHashBlake2b.Should().Be(x.mei.EnvironmentHashBlake2b);
        signed.Reason.Should().StartWith("cinema.ctve.score|pass|");
        CinematicIntegrityScorer.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = BuildSignedInputs();
        var b = BuildSignedInputs();
        var signedA = CinematicIntegrityScorer.Sign(
            CinematicIntegrityScorer.Score(Beat, a.phash, a.motion, a.lipsync, a.env, a.ens, a.mei), D, E, N);
        var signedB = CinematicIntegrityScorer.Sign(
            CinematicIntegrityScorer.Score(Beat, b.phash, b.motion, b.lipsync, b.env, b.ens, b.mei), D, E, N);
        signedA.ScoreHashBlake2b.Should().Be(signedB.ScoreHashBlake2b);
        signedA.SignatureHex.Should().Be(signedB.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verification()
    {
        var x = BuildSignedInputs();
        var signed = CinematicIntegrityScorer.Sign(
            CinematicIntegrityScorer.Score(Beat, x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei), D, E, N);
        var tampered = signed with { Aggregate = signed.Aggregate * 0.5 };
        CinematicIntegrityScorer.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Any_guard_failure_propagates_to_runtime_and_aggregate()
    {
        // Phoneme onset desynced by 1000ms -> lipsync guard rejects.
        var desynced = new[] { new PhonemeOnset(2000, "K") };
        var x = BuildSignedInputs(phonemes: desynced);
        x.lipsync.Pass.Should().BeFalse();

        var draft = CinematicIntegrityScorer.Score(Beat, x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei);
        draft.RuntimeIntegrity.Should().Be(0.0);
        draft.Pass.Should().BeFalse();
        draft.FailedAxis.Should().BeOneOf("Acoustic", "Runtime");
        draft.Reason.Should().StartWith("cinema.ctve.score|reject|");
    }

    [Fact]
    public void Low_emotional_tensor_fails_emotional_axis_under_floor()
    {
        var x = BuildSignedInputs(tensor: SignedLowTensor());
        var draft = CinematicIntegrityScorer.Score(Beat, x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei);
        draft.EmotionalIntegrity.Should().Be(0.0);
        draft.Pass.Should().BeFalse();
        draft.Reason.Should().Contain("axis=");
    }

    [Fact]
    public void Beat_mismatch_throws_with_namespace()
    {
        var x = BuildSignedInputs();
        var act = () => CinematicIntegrityScorer.Score(
            "beat_other", x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.score|beat-mismatch*");
    }

    [Fact]
    public void Unsigned_phash_throws_with_namespace()
    {
        var x = BuildSignedInputs();
        var unsigned = x.phash with { GuardHashBlake2b = "", SignatureHex = "" };
        var act = () => CinematicIntegrityScorer.Score(
            Beat, unsigned, x.motion, x.lipsync, x.env, x.ens, x.mei);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.score|phash-unsigned");
    }

    [Fact]
    public void Unsigned_motion_throws_with_namespace()
    {
        var x = BuildSignedInputs();
        var unsigned = x.motion with { GuardHashBlake2b = "", SignatureHex = "" };
        var act = () => CinematicIntegrityScorer.Score(
            Beat, x.phash, unsigned, x.lipsync, x.env, x.ens, x.mei);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.score|motion-unsigned");
    }

    [Fact]
    public void Unsigned_environment_throws_with_namespace()
    {
        var x = BuildSignedInputs();
        var unsigned = x.env with { GuardHashBlake2b = "", SignatureHex = "" };
        var act = () => CinematicIntegrityScorer.Score(
            Beat, x.phash, x.motion, x.lipsync, unsigned, x.ens, x.mei);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.score|environment-unsigned");
    }

    [Fact]
    public void Empty_beat_id_throws_with_namespace()
    {
        var x = BuildSignedInputs();
        var act = () => CinematicIntegrityScorer.Score(
            "", x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.score|beat-id-empty");
    }

    [Fact]
    public void Integrity_floor_out_of_range_throws_with_namespace()
    {
        var x = BuildSignedInputs();
        var act = () => CinematicIntegrityScorer.Score(
            Beat, x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei, integrityFloor: 1.5);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.score|integrity-floor-out-of-range*");
    }

    [Fact]
    public void All_eight_scalars_are_clamped_to_unit_interval()
    {
        var x = BuildSignedInputs();
        var draft = CinematicIntegrityScorer.Score(Beat, x.phash, x.motion, x.lipsync, x.env, x.ens, x.mei);
        new[]
        {
            draft.PerformanceIntegrity, draft.MotionIntegrity, draft.EnvironmentIntegrity,
            draft.EmotionalIntegrity, draft.CinematicIntegrity, draft.AcousticIntegrity,
            draft.NativityIntegrity, draft.RuntimeIntegrity, draft.Aggregate
        }.Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }
}
