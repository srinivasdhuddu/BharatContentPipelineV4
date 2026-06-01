// Bharat Cinema OS - Epic CTVE-6 tests. CtveDemoGate.
//
// Test class name `CtveDemoGateTests` avoids the
// charter-filter substrings `Live`, `E2E`, `LiveService`.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using Xunit;

namespace IntegrationTests.Ctve;

[Trait("Phase", "Ctve-6-DemoGate")]
public sealed class CtveDemoGateTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_ctve6";

    /// <summary>Bytes that walk in luminance and are byte-differing frame-to-frame.</summary>
    private static IReadOnlyList<byte[]> RealFrames(int count = 5, int len = 64)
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

    private static IReadOnlyList<byte[]> FrozenFrames(int count = 5, int len = 64)
    {
        var arr = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new byte[len];
            for (int j = 0; j < len; j++) arr[i][j] = 0x80;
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

    private static MeiEnvironmentReceipt SignedMei(EnsEmotionalTensor t) =>
        MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(t, "founders-arc", "bharat-classical"),
            D, E, N);

    private readonly record struct Pipeline(
        PHashGuardReceipt Phash,
        MotionLivenessReceipt Motion,
        LipsyncTruthReceipt Lipsync,
        EnvironmentReactivityReceipt Env,
        CinematicIntegrityScoreReceipt Score);

    private static Pipeline BuildHealthy(
        IReadOnlyList<byte[]>? frames = null,
        IReadOnlyList<PhonemeOnset>? phonemes = null)
    {
        var ens = SignedTensor();
        var mei = SignedMei(ens);
        var f = frames ?? RealFrames();
        var phash = PlaceholderPHashGuard.Sign(PlaceholderPHashGuard.Inspect(Beat, f), D, E, N);
        var motion = MotionLivenessGuard.Sign(MotionLivenessGuard.Inspect(Beat, f), D, E, N);
        var lipsync = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect(Beat, phonemes ?? AlignedPhonemes(), AlignedMouthShapes()), D, E, N);
        var env = EnvironmentReactivityGuard.Sign(
            EnvironmentReactivityGuard.Inspect(Beat, mei, f), D, E, N);
        var score = CinematicIntegrityScorer.Sign(
            CinematicIntegrityScorer.Score(Beat, phash, motion, lipsync, env, ens, mei), D, E, N);
        return new Pipeline(phash, motion, lipsync, env, score);
    }

    [Fact]
    public void Healthy_pipeline_authorises_and_signature_verifies()
    {
        var p = BuildHealthy();
        var auth = CtveDemoGate.Authorise(Beat, p.Phash, p.Motion, p.Lipsync, p.Env, p.Score, D, E, N);

        auth.Schema.Should().Be(CtveDemoAuthorisationReceipt.SchemaTag);
        auth.BeatId.Should().Be(Beat);
        auth.ScoreHashBlake2b.Should().Be(p.Score.ScoreHashBlake2b);
        auth.PHashGuardHashBlake2b.Should().Be(p.Phash.GuardHashBlake2b);
        auth.MotionGuardHashBlake2b.Should().Be(p.Motion.GuardHashBlake2b);
        auth.LipsyncGuardHashBlake2b.Should().Be(p.Lipsync.GuardHashBlake2b);
        auth.EnvironmentGuardHashBlake2b.Should().Be(p.Env.GuardHashBlake2b);
        auth.Reason.Should().StartWith("cinema.ctve.gate|authorised|");
        CtveDemoGate.Verify(auth, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = BuildHealthy();
        var b = BuildHealthy();
        var ra = CtveDemoGate.Authorise(Beat, a.Phash, a.Motion, a.Lipsync, a.Env, a.Score, D, E, N);
        var rb = CtveDemoGate.Authorise(Beat, b.Phash, b.Motion, b.Lipsync, b.Env, b.Score, D, E, N);
        ra.AuthorisationHashBlake2b.Should().Be(rb.AuthorisationHashBlake2b);
        ra.SignatureHex.Should().Be(rb.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verification_of_authorisation_receipt()
    {
        var p = BuildHealthy();
        var auth = CtveDemoGate.Authorise(Beat, p.Phash, p.Motion, p.Lipsync, p.Env, p.Score, D, E, N);
        var tampered = auth with { Aggregate = auth.Aggregate * 0.5 };
        CtveDemoGate.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Frozen_frames_must_trip_gate_and_write_no_authorisation()
    {
        // CTVE-6 DoD gate test: an I4 dry-run with deliberately
        // fake (frozen) frames must throw CtveGuardFailedException
        // and write NO authorisation. Frozen frames trip motion
        // (repeated pairs energy=0).
        var p = BuildHealthy(frames: FrozenFrames());
        p.Motion.Pass.Should().BeFalse();

        Action act = () => CtveDemoGate.Authorise(Beat, p.Phash, p.Motion, p.Lipsync, p.Env, p.Score, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.FailingGuard == "motion");
    }

    [Fact]
    public void Tampered_phash_signature_trips_gate()
    {
        var p = BuildHealthy();
        var bad = p.Phash with { MinObservedDistance = p.Phash.MinObservedDistance + 1 };
        Action act = () => CtveDemoGate.Authorise(Beat, bad, p.Motion, p.Lipsync, p.Env, p.Score, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.FailingGuard == "phash"
                     && ex.GuardReason.Contains("signature-invalid"));
    }

    [Fact]
    public void Tampered_motion_signature_trips_gate()
    {
        var p = BuildHealthy();
        var bad = p.Motion with { MeanPairEnergy = p.Motion.MeanPairEnergy * 0.5 };
        Action act = () => CtveDemoGate.Authorise(Beat, p.Phash, bad, p.Lipsync, p.Env, p.Score, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.FailingGuard == "motion");
    }

    [Fact]
    public void Tampered_lipsync_signature_trips_gate()
    {
        var p = BuildHealthy();
        var bad = p.Lipsync with { MaxDesyncMs = p.Lipsync.MaxDesyncMs + 1 };
        Action act = () => CtveDemoGate.Authorise(Beat, p.Phash, p.Motion, bad, p.Env, p.Score, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.FailingGuard == "lipsync");
    }

    [Fact]
    public void Tampered_environment_signature_trips_gate()
    {
        var p = BuildHealthy();
        var bad = p.Env with { LuminanceRange = p.Env.LuminanceRange * 0.5 };
        Action act = () => CtveDemoGate.Authorise(Beat, p.Phash, p.Motion, p.Lipsync, bad, p.Score, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.FailingGuard == "environment");
    }

    [Fact]
    public void Tampered_score_signature_trips_gate()
    {
        var p = BuildHealthy();
        var bad = p.Score with { Aggregate = p.Score.Aggregate * 0.5 };
        Action act = () => CtveDemoGate.Authorise(Beat, p.Phash, p.Motion, p.Lipsync, p.Env, bad, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.FailingGuard == "score");
    }

    [Fact]
    public void Spliced_score_with_foreign_guard_hash_trips_gate()
    {
        // Build a second pipeline, then sign a score that
        // references foreign guard hashes and present the
        // original guards. The signed score itself is valid; the
        // cross-binding check must still fail.
        var p = BuildHealthy();
        // Different frames yield a different PHash hash entirely.
        var otherFrames = RealFrames(count: 6, len: 32);
        var other = BuildHealthy(frames: otherFrames);
        other.Phash.GuardHashBlake2b.Should().NotBe(p.Phash.GuardHashBlake2b);
        // Re-sign a score with a mismatched guard hash.
        var fakeScore = CinematicIntegrityScorer.Sign(
            p.Score with { PHashGuardHashBlake2b = other.Phash.GuardHashBlake2b, ScoreHashBlake2b = "", SignatureHex = "" },
            D, E, N);
        // The fake score's own signature verifies in isolation.
        CinematicIntegrityScorer.Verify(fakeScore, E, N).Should().BeTrue();

        Action act = () => CtveDemoGate.Authorise(Beat, p.Phash, p.Motion, p.Lipsync, p.Env, fakeScore, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.FailingGuard == "score"
                     && ex.GuardReason.Contains("score-hash-mismatch")
                     && ex.GuardReason.Contains("guard=phash"));
    }

    [Fact]
    public void Beat_mismatch_trips_gate()
    {
        var p = BuildHealthy();
        Action act = () => CtveDemoGate.Authorise("beat_other", p.Phash, p.Motion, p.Lipsync, p.Env, p.Score, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.GuardReason.Contains("beat-mismatch"));
    }

    [Fact]
    public void Empty_beat_id_trips_gate()
    {
        var p = BuildHealthy();
        Action act = () => CtveDemoGate.Authorise("", p.Phash, p.Motion, p.Lipsync, p.Env, p.Score, D, E, N);
        act.Should().Throw<CtveGuardFailedException>()
           .Where(ex => ex.GuardReason.Contains("beat-id-empty"));
    }
}
