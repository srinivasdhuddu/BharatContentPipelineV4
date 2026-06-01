// Bharat Cinema OS · Tier 6.10 — TSR per-character runtime application lock.
// Env: RUN_TIER6_10_TSR_RUNTIME_LOCK=1
// Class name avoids "Live" substring.
// Ns: cinema.metaphysics.tsr.runtime

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Observer.V1;
using SharedLibrary.Intelligence.Tsr.V1;
using SharedLibrary.Intelligence.Tsr.V1.Runtime;
using Xunit;

namespace StackDiscipline.Tier610TsrRuntimeLockGate;

public sealed class Tier610TsrRuntimeLockGate
{
    private const string Ns = "cinema.metaphysics.tsr.runtime";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_10_TSR_RUNTIME_LOCK") == "1";

    private static SubjectiveTimeCurve Curve(string id = "arjuna")
    {
        var knots = new List<SubjectiveTimeKnot>
        {
            new(0.0, 0.0),
            new(1.0, 2.0),
            new(2.0, 4.0),
        };
        return TsrCurveSigner.Mint(id, knots, D, E, N);
    }
    private static LivedState MidTension() => new(0, 0, 0, 0, 0, 0.5, 0);

    // ── Ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Pinned() =>
        TsrRuntimeApplicationReceipt.SchemaTag.Should().Be("cinema.metaphysics.tsr.runtime.v1");
    [Fact] public void Ns_Pinned() =>
        TsrRuntimeApplicationSigner.Ns.Should().Be(Ns);
    [Fact] public void Tolerance_Pinned() =>
        TsrRuntimeApplicationReceipt.ObjectiveTimeMatchTolerance.Should().Be(1e-12);

    // ── Env-gated facts ──────────────────────────────────────────────
    [Fact] public void Apply_And_Verify_Round_Trip()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var r = TsrRuntimeApplicationSigner.Apply("job-001", "kt-001", "arjuna", 42, h, D, E, N);
        r.JobId.Should().Be("job-001");
        r.KernelTraceId.Should().Be("kt-001");
        r.CharacterId.Should().Be("arjuna");
        r.FrameIndex.Should().Be(42);
        r.HintsContentId.Should().Be(h.ContentIdBlake2b);
        r.CurveContentId.Should().Be(c.ContentIdBlake2b);
        r.SubjectiveTime.Should().Be(h.SubjectiveTime);
        TsrRuntimeApplicationSigner.Verify(r, h, E, N).Should().BeTrue();
    }

    [Fact] public void Determinism_Byte_Identical_Replay()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var a = TsrRuntimeApplicationSigner.Apply("job-001", "kt-001", "arjuna", 7, h, D, E, N);
        var b = TsrRuntimeApplicationSigner.Apply("job-001", "kt-001", "arjuna", 7, h, D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Different_FrameIndex_Different_Receipt()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var f1 = TsrRuntimeApplicationSigner.Apply("job-001", "kt-001", "arjuna", 7, h, D, E, N);
        var f2 = TsrRuntimeApplicationSigner.Apply("job-001", "kt-001", "arjuna", 8, h, D, E, N);
        f1.ReceiptHashBlake2b.Should().NotBe(f2.ReceiptHashBlake2b);
        f1.SignatureHex.Should().NotBe(f2.SignatureHex);
    }

    [Fact] public void Empty_JobId_Refused()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        Action act = () => TsrRuntimeApplicationSigner.Apply("", "kt", "arjuna", 0, h, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*job-id-empty*");
    }

    [Fact] public void Empty_KernelTraceId_Refused()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        Action act = () => TsrRuntimeApplicationSigner.Apply("job", "", "arjuna", 0, h, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*kernel-trace-id-empty*");
    }

    [Fact] public void Empty_CharacterId_Refused()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        Action act = () => TsrRuntimeApplicationSigner.Apply("job", "kt", "", 0, h, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*character-id-empty*");
    }

    [Fact] public void Negative_Frame_Refused()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        Action act = () => TsrRuntimeApplicationSigner.Apply("job", "kt", "arjuna", -1, h, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*frame-negative*");
    }

    [Fact] public void Character_Id_Mismatch_Refused()
    {
        if (!Active) return;
        var c = Curve("arjuna");
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        // hints binds to "arjuna" but Apply called with different character
        Action act = () => TsrRuntimeApplicationSigner.Apply("job", "kt", "krishna", 0, h, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*character-id-mismatch*");
    }

    [Fact] public void Forged_Hints_Refused_At_Apply()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var forged = h with { MotionBlurFactor = 999.0 };
        Action act = () => TsrRuntimeApplicationSigner.Apply("job", "kt", "arjuna", 0, forged, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*hints-unverified*");
    }

    [Fact] public void Tampered_FrameIndex_Breaks_Verify()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var r = TsrRuntimeApplicationSigner.Apply("job", "kt", "arjuna", 1, h, D, E, N);
        var tampered = r with { FrameIndex = 99 };
        TsrRuntimeApplicationSigner.Verify(tampered, h, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_JobId_Breaks_Verify()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var r = TsrRuntimeApplicationSigner.Apply("job-A", "kt", "arjuna", 1, h, D, E, N);
        var tampered = r with { JobId = "job-B" };
        TsrRuntimeApplicationSigner.Verify(tampered, h, E, N).Should().BeFalse();
    }

    [Fact] public void Different_Hints_Reject_Verify()
    {
        if (!Active) return;
        var c = Curve();
        var h1 = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var h2 = TsrCompiler.EmitHints(c, 0.75, MidTension(), D, E, N);
        var r = TsrRuntimeApplicationSigner.Apply("job", "kt", "arjuna", 0, h1, D, E, N);
        TsrRuntimeApplicationSigner.Verify(r, h2, E, N).Should().BeFalse();
    }

    [Fact] public void Tampered_ReceiptHash_Breaks_Verify()
    {
        if (!Active) return;
        var c = Curve();
        var h = TsrCompiler.EmitHints(c, 0.5, MidTension(), D, E, N);
        var r = TsrRuntimeApplicationSigner.Apply("job", "kt", "arjuna", 0, h, D, E, N);
        var forged = r with { ReceiptHashBlake2b = new string('A', 64) };
        TsrRuntimeApplicationSigner.Verify(forged, h, E, N).Should().BeFalse();
    }
}
