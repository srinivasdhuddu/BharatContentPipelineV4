// Bharat Cinema OS - Epic CTVE-3 tests. LipsyncTruthGuard.
//
// Test class name `LipsyncTruthGuardTests` deliberately avoids
// the charter-filter substrings `Live`, `E2E`, `LiveService`
// (the inviolable charter filter is `FullyQualifiedName!~Live&
// FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService` — a
// substring exclude that bit CTVE-2 first attempt). Verified
// against the recorded "Charter-filter naming hazard" note in
// /memories/repo/cinema-os-substitution-debt.md.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using Xunit;

namespace IntegrationTests.Ctve;

[Trait("Phase", "Ctve-3-LipsyncTruth")]
public sealed class LipsyncTruthGuardTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    /// <summary>Phonemes at 100,200,300,400 ms — Krishna/Arjuna fixture.</summary>
    private static IReadOnlyList<PhonemeOnset> AlignedPhonemes() => new[]
    {
        new PhonemeOnset(100, "K"),
        new PhonemeOnset(200, "R"),
        new PhonemeOnset(300, "I"),
        new PhonemeOnset(400, "SH"),
    };

    /// <summary>Mouth shape transitions at exactly 100,200,300,400 ms — zero desync.</summary>
    private static IReadOnlyList<MouthShapeSample> AlignedMouthShapes() => new[]
    {
        new MouthShapeSample(0,   "M"),
        new MouthShapeSample(100, "O"),
        new MouthShapeSample(200, "A"),
        new MouthShapeSample(300, "I"),
        new MouthShapeSample(400, "E"),
    };

    /// <summary>Mouth shape transitions shifted by 200 ms (300,400,500,600). Phoneme 0 vs nearest transition 300 -> 200 ms desync. Trips at default tolerance 120.</summary>
    private static IReadOnlyList<MouthShapeSample> DesyncedMouthShapes() => new[]
    {
        new MouthShapeSample(0,   "M"),
        new MouthShapeSample(300, "O"),
        new MouthShapeSample(400, "A"),
        new MouthShapeSample(500, "I"),
        new MouthShapeSample(600, "E"),
    };

    /// <summary>Mouth shape transitions shifted by 50 ms (150,250,350,450). Max desync 50 ms; default tolerance 120 -> pass; custom 40 -> reject.</summary>
    private static IReadOnlyList<MouthShapeSample> SlightlyOffMouthShapes() => new[]
    {
        new MouthShapeSample(0,   "M"),
        new MouthShapeSample(150, "O"),
        new MouthShapeSample(250, "A"),
        new MouthShapeSample(350, "I"),
        new MouthShapeSample(450, "E"),
    };

    [Fact]
    public void Aligned_phonemes_pass_and_signature_verifies()
    {
        var draft = LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), AlignedMouthShapes());
        var signed = LipsyncTruthGuard.Sign(draft, D, E, N);

        signed.Pass.Should().BeTrue();
        signed.Schema.Should().Be(LipsyncTruthReceipt.SchemaTag);
        signed.PhonemeCount.Should().Be(4);
        signed.MouthShapeCount.Should().Be(5);
        signed.TransitionCount.Should().Be(4);
        signed.MaxDesyncMs.Should().Be(0.0);
        signed.MeanDesyncMs.Should().Be(0.0);
        signed.Reason.Should().StartWith("cinema.ctve.lipsync|pass|");
        LipsyncTruthGuard.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Phoneme_desynced_by_200ms_must_trip_the_guard()
    {
        // CTVE DoD #6 negative-path requirement.
        var draft = LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), DesyncedMouthShapes());

        draft.Pass.Should().BeFalse();
        draft.MaxDesyncMs.Should().BeGreaterThanOrEqualTo(200.0);
        draft.MaxDesyncPhonemeIndex.Should().Be(0);
        draft.Reason.Should().StartWith("cinema.ctve.lipsync|reject|phoneme-index=0|");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), AlignedMouthShapes()), D, E, N);
        var b = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), AlignedMouthShapes()), D, E, N);
        a.GuardHashBlake2b.Should().Be(b.GuardHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.TrackHashBlake2b.Should().Be(b.TrackHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verification()
    {
        var signed = LipsyncTruthGuard.Sign(
            LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), AlignedMouthShapes()), D, E, N);
        var tampered = signed with { MaxDesyncMs = 50.0 };
        LipsyncTruthGuard.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Custom_tolerance_can_force_otherwise_passing_track_to_reject()
    {
        var passing = LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), SlightlyOffMouthShapes());
        passing.Pass.Should().BeTrue();
        passing.MaxDesyncMs.Should().BeApproximately(50.0, 1e-6);

        var strict = LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), SlightlyOffMouthShapes(), toleranceMs: 40.0);
        strict.Pass.Should().BeFalse();
        strict.Reason.Should().Contain("tolerance=40.000");
    }

    [Fact]
    public void Single_mouth_shape_throws_with_namespace()
    {
        var shapes = new[] { new MouthShapeSample(0, "M") };
        var act = () => LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), shapes);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|mouth-shapes-insufficient*");
    }

    [Fact]
    public void Mouth_shapes_with_no_transitions_throws_with_namespace()
    {
        var shapes = new[]
        {
            new MouthShapeSample(0, "M"),
            new MouthShapeSample(100, "M"),
            new MouthShapeSample(200, "M"),
        };
        var act = () => LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), shapes);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|mouth-shapes-no-transitions*");
    }

    [Fact]
    public void Empty_phonemes_throws_with_namespace()
    {
        var act = () => LipsyncTruthGuard.Inspect("beat_ctve3", Array.Empty<PhonemeOnset>(), AlignedMouthShapes());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|phonemes-empty");
    }

    [Fact]
    public void Empty_beat_id_throws_with_namespace()
    {
        var act = () => LipsyncTruthGuard.Inspect("", AlignedPhonemes(), AlignedMouthShapes());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|beat-id-empty");
    }

    [Fact]
    public void Negative_phoneme_time_throws_with_namespace()
    {
        var bad = new[] { new PhonemeOnset(-1, "K") };
        var act = () => LipsyncTruthGuard.Inspect("beat_ctve3", bad, AlignedMouthShapes());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|phoneme-time-negative*");
    }

    [Fact]
    public void Empty_phoneme_label_throws_with_namespace()
    {
        var bad = new[] { new PhonemeOnset(100, "") };
        var act = () => LipsyncTruthGuard.Inspect("beat_ctve3", bad, AlignedMouthShapes());
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|phoneme-label-empty*");
    }

    [Fact]
    public void Tolerance_out_of_range_throws_with_namespace()
    {
        var act = () => LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), AlignedMouthShapes(), toleranceMs: 0);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|tolerance-out-of-range*");

        var actHigh = () => LipsyncTruthGuard.Inspect("beat_ctve3", AlignedPhonemes(), AlignedMouthShapes(), toleranceMs: 99_999);
        actHigh.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ctve.lipsync|tolerance-out-of-range*");
    }
}
