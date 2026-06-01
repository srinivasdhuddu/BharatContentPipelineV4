// Epic L5 - PLE N1 Telugu grammar LOCK charter tests.
// Charter-safe: namespace IntegrationTests.PleN1, class PleN1TeluguGrammarLockTests.
// No Live/E2E/LiveService substrings.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ple.V1;
using Xunit;

namespace IntegrationTests.PleN1;

[Trait("Phase", "Real-Cinema-OS-L5")]
public sealed class PleN1TeluguGrammarLockTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static PleGrammarPacket SignedLocked() =>
        PleGrammarSigner.Sign(PleN1TeluguGrammarLock.BuildLocked(), D, E, N);

    [Fact]
    public void BuildLocked_returns_canonical_n1_telugu_values()
    {
        var p = PleN1TeluguGrammarLock.BuildLocked();
        p.NativityAxisTag.Should().Be("N1-telugu");
        p.GestureRhythm.Should().Be(PleN1TeluguGrammarLock.LockedGestureRhythm);
        p.EyeContactNorm.Should().Be(PleN1TeluguGrammarLock.LockedEyeContactNorm);
        p.SilenceBehaviour.Should().Be(PleN1TeluguGrammarLock.LockedSilenceBehaviour);
        p.DevotionalIntensity.Should().Be(PleN1TeluguGrammarLock.LockedDevotionalIntensity);
        p.CinematicTiming.Should().Be(PleN1TeluguGrammarLock.LockedCinematicTiming);
    }

    [Fact]
    public void BuildLocked_replay_is_byte_identical()
    {
        var a = PleGrammarSigner.Sign(PleN1TeluguGrammarLock.BuildLocked(), D, E, N);
        var b = PleGrammarSigner.Sign(PleN1TeluguGrammarLock.BuildLocked(), D, E, N);
        a.PacketHashBlake2b.Should().Be(b.PacketHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void MatchesLocked_true_for_canonical_packet()
    {
        PleN1TeluguGrammarLock.MatchesLocked(PleN1TeluguGrammarLock.BuildLocked()).Should().BeTrue();
    }

    [Fact]
    public void MatchesLocked_false_when_any_axis_differs()
    {
        var p = PleN1TeluguGrammarLock.BuildLocked() with { GestureRhythm = 0.41 };
        PleN1TeluguGrammarLock.MatchesLocked(p).Should().BeFalse();
    }

    [Fact]
    public void MatchesLocked_false_when_nativity_tag_differs()
    {
        var p = PleN1TeluguGrammarLock.BuildLocked() with { NativityAxisTag = "N2-tamil" };
        PleN1TeluguGrammarLock.MatchesLocked(p).Should().BeFalse();
    }

    [Fact]
    public void Audit_pass_for_signed_canonical_n1_packet()
    {
        var p = SignedLocked();
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.Pass.Should().BeTrue();
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisNone);
        receipt.SourcePacketHashBlake2b.Should().Be(p.PacketHashBlake2b);
        PleN1TeluguGrammarLock.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Audit_replay_is_byte_identical()
    {
        var p = SignedLocked();
        var a = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        var b = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        a.AuditHashBlake2b.Should().Be(b.AuditHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Audit_tamper_breaks_verification()
    {
        var p = SignedLocked();
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        var tampered = receipt with { Reason = "tampered" };
        PleN1TeluguGrammarLock.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Audit_rejects_unsigned_packet()
    {
        var unsigned = PleN1TeluguGrammarLock.BuildLocked();
        FluentActions.Invoking(() => PleN1TeluguGrammarLock.Audit(unsigned, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*packet-unsigned*");
    }

    [Fact]
    public void Audit_rejects_packet_with_invalid_signature()
    {
        var p = SignedLocked();
        var forged = p with { SignatureHex = "DEADBEEF" };
        FluentActions.Invoking(() => PleN1TeluguGrammarLock.Audit(forged, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*packet-signature-invalid*");
    }

    [Fact]
    public void Audit_fail_nativity_tag_axis_when_tag_differs()
    {
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble(
                "N2-tamil",
                PleN1TeluguGrammarLock.LockedGestureRhythm,
                PleN1TeluguGrammarLock.LockedEyeContactNorm,
                PleN1TeluguGrammarLock.LockedSilenceBehaviour,
                PleN1TeluguGrammarLock.LockedDevotionalIntensity,
                PleN1TeluguGrammarLock.LockedCinematicTiming),
            D, E, N);
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.Pass.Should().BeFalse();
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisNativityTag);
    }

    [Fact]
    public void Audit_fail_gesture_rhythm_axis()
    {
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble(
                "N1-telugu",
                0.41,
                PleN1TeluguGrammarLock.LockedEyeContactNorm,
                PleN1TeluguGrammarLock.LockedSilenceBehaviour,
                PleN1TeluguGrammarLock.LockedDevotionalIntensity,
                PleN1TeluguGrammarLock.LockedCinematicTiming),
            D, E, N);
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.Pass.Should().BeFalse();
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisGestureRhythm);
    }

    [Fact]
    public void Audit_fail_eye_contact_norm_axis()
    {
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble(
                "N1-telugu",
                PleN1TeluguGrammarLock.LockedGestureRhythm,
                0.56,
                PleN1TeluguGrammarLock.LockedSilenceBehaviour,
                PleN1TeluguGrammarLock.LockedDevotionalIntensity,
                PleN1TeluguGrammarLock.LockedCinematicTiming),
            D, E, N);
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.Pass.Should().BeFalse();
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisEyeContactNorm);
    }

    [Fact]
    public void Audit_fail_silence_behaviour_axis()
    {
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble(
                "N1-telugu",
                PleN1TeluguGrammarLock.LockedGestureRhythm,
                PleN1TeluguGrammarLock.LockedEyeContactNorm,
                0.71,
                PleN1TeluguGrammarLock.LockedDevotionalIntensity,
                PleN1TeluguGrammarLock.LockedCinematicTiming),
            D, E, N);
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.Pass.Should().BeFalse();
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisSilenceBehaviour);
    }

    [Fact]
    public void Audit_fail_devotional_intensity_axis()
    {
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble(
                "N1-telugu",
                PleN1TeluguGrammarLock.LockedGestureRhythm,
                PleN1TeluguGrammarLock.LockedEyeContactNorm,
                PleN1TeluguGrammarLock.LockedSilenceBehaviour,
                0.86,
                PleN1TeluguGrammarLock.LockedCinematicTiming),
            D, E, N);
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.Pass.Should().BeFalse();
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisDevotionalIntensity);
    }

    [Fact]
    public void Audit_fail_cinematic_timing_axis()
    {
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble(
                "N1-telugu",
                PleN1TeluguGrammarLock.LockedGestureRhythm,
                PleN1TeluguGrammarLock.LockedEyeContactNorm,
                PleN1TeluguGrammarLock.LockedSilenceBehaviour,
                PleN1TeluguGrammarLock.LockedDevotionalIntensity,
                0.31),
            D, E, N);
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.Pass.Should().BeFalse();
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisCinematicTiming);
    }

    [Fact]
    public void Audit_axis_walk_order_nativity_then_gesture()
    {
        // Both nativity tag AND gesture rhythm wrong -> nativity is
        // walked first, so FailedAxis must be nativity-axis-tag.
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble(
                "N2-tamil",
                0.99,
                PleN1TeluguGrammarLock.LockedEyeContactNorm,
                PleN1TeluguGrammarLock.LockedSilenceBehaviour,
                PleN1TeluguGrammarLock.LockedDevotionalIntensity,
                PleN1TeluguGrammarLock.LockedCinematicTiming),
            D, E, N);
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisNativityTag);
    }

    [Fact]
    public void Audit_records_expected_and_observed_axes()
    {
        var p = SignedLocked();
        var receipt = PleN1TeluguGrammarLock.Audit(p, D, E, N);
        receipt.ExpectedGestureRhythm.Should().Be(PleN1TeluguGrammarLock.LockedGestureRhythm);
        receipt.ExpectedEyeContactNorm.Should().Be(PleN1TeluguGrammarLock.LockedEyeContactNorm);
        receipt.ExpectedSilenceBehaviour.Should().Be(PleN1TeluguGrammarLock.LockedSilenceBehaviour);
        receipt.ExpectedDevotionalIntensity.Should().Be(PleN1TeluguGrammarLock.LockedDevotionalIntensity);
        receipt.ExpectedCinematicTiming.Should().Be(PleN1TeluguGrammarLock.LockedCinematicTiming);
        receipt.ObservedGestureRhythm.Should().Be(p.GestureRhythm);
        receipt.ObservedCinematicTiming.Should().Be(p.CinematicTiming);
    }

    [Fact]
    public void N1_telugu_grammar_lock_end_to_end_pin()
    {
        // Pin the entire N1 (T7,N1,F1) launch posture in a single
        // assertion bundle so future drift surfaces immediately.
        PleN1TeluguGrammarLock.NativityAxisTag.Should().Be("N1-telugu");
        PleN1TeluguGrammarLock.LockedGestureRhythm.Should().Be(0.40);
        PleN1TeluguGrammarLock.LockedEyeContactNorm.Should().Be(0.55);
        PleN1TeluguGrammarLock.LockedSilenceBehaviour.Should().Be(0.70);
        PleN1TeluguGrammarLock.LockedDevotionalIntensity.Should().Be(0.85);
        PleN1TeluguGrammarLock.LockedCinematicTiming.Should().Be(0.30);

        var signedPacket = SignedLocked();
        PleGrammarSigner.Verify(signedPacket, E, N).Should().BeTrue();

        var audit = PleN1TeluguGrammarLock.Audit(signedPacket, D, E, N);
        audit.Pass.Should().BeTrue();
        audit.FailedAxis.Should().Be(PleN1TeluguGrammarAuditReceipt.AxisNone);
        PleN1TeluguGrammarLock.Verify(audit, E, N).Should().BeTrue();
    }
}
