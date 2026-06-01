// Bharat Cinema OS · Tier 6.5 / EpicDerivations E42 + E49 + E51 lock gate.
// Env: RUN_TIER6_5_EPIC_DERIVATIONS_LOCK=1
// (Class name uses "EpicDerivations" — no "live" substring.)

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Aft.V1;
using SharedLibrary.Intelligence.Ccg.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Crc.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace StackDiscipline.Tier65EpicDerivationsE42E49E51LockGate;

public sealed class Tier65EpicDerivationsE42E49E51LockGate
{
    private const string NsAft = "cinema.aft.field";
    private const string NsCcg = "cinema.ccg.continuity";
    private const string NsCrc = "cinema.crc.reflection";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_5_EPIC_DERIVATIONS_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Aft_Pinned() => AcousticFieldDelta.SchemaTag.Should().Be("cinema.aft.field.v1");
    [Fact] public void Schema_Ccg_Pinned() => CulturalContinuityClaim.SchemaTag.Should().Be("cinema.ccg.continuity.v1");
    [Fact] public void Schema_Crc_Pinned() => CinematicReflectionScore.SchemaTag.Should().Be("cinema.crc.reflection.v1");
    [Fact] public void Ns_Aft_Pinned()     => AcousticFieldTensorDeriver.Ns.Should().Be(NsAft);
    [Fact] public void Ns_Ccg_Pinned()     => CulturalContinuityGovernor.Ns.Should().Be(NsCcg);
    [Fact] public void Ns_Crc_Pinned()     => CinematicReflectionCycle.Ns.Should().Be(NsCrc);
    [Fact] public void Crc_MaxIterations_Three() => CinematicReflectionScore.MaxIterations.Should().Be(3);
    [Fact] public void Crc_Verdicts_Locked() => CinematicReflectionScore.ValidVerdicts.Should()
        .BeEquivalentTo(new[]{"converged","converging","diverging","initial"});
    [Fact] public void Ccg_Verdicts_Locked() => CulturalContinuityClaim.ValidVerdicts.Should()
        .BeEquivalentTo(new[]{"ok","warn","veto"});

    // ── E42 AFT env-gated ────────────────────────────────────────────
    [Fact] public void Aft_Sign_Verify_RoundTrip()
    {
        if (!Active) return;
        var t = MakeEns("b-1");
        var f = AcousticFieldTensorDeriver.Derive(t, D, E, N);
        AcousticFieldTensorDeriver.Verify(f, E, N).Should().BeTrue();
        f.FieldHashBlake2b.Should().NotBeNullOrEmpty();
        f.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact] public void Aft_Determinism_Replay()
    {
        if (!Active) return;
        var t = MakeEns("b-det", divinity: 0.85, awe: 0.7);
        var a = AcousticFieldTensorDeriver.Derive(t, D, E, N);
        var b = AcousticFieldTensorDeriver.Derive(t, D, E, N);
        a.FieldHashBlake2b.Should().Be(b.FieldHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Aft_Cathedral_Beats_Chamber_RoomSize()
    {
        if (!Active) return;
        var cathedral = MakeEns("b-cat", divinity: 0.95, awe: 0.95, intimacy: 0.05);
        var chamber   = MakeEns("b-chm", divinity: 0.10, awe: 0.10, intimacy: 0.95);
        var fc = AcousticFieldTensorDeriver.Derive(cathedral, D, E, N);
        var fh = AcousticFieldTensorDeriver.Derive(chamber, D, E, N);
        fc.RoomSizeMeters.Should().BeGreaterThan(fh.RoomSizeMeters);
        fc.ReverbDecayMs.Should().BeGreaterThan(fh.ReverbDecayMs);
    }

    [Fact] public void Aft_War_Pushes_Bass_Lower()
    {
        if (!Active) return;
        var calm = MakeEns("b-calm", warPressure: 0.0, fear: 0.0, intimacy: 0.9);
        var war  = MakeEns("b-war",  warPressure: 0.95, fear: 0.9, intimacy: 0.0);
        var fc = AcousticFieldTensorDeriver.Derive(calm, D, E, N);
        var fw = AcousticFieldTensorDeriver.Derive(war, D, E, N);
        // war should LOWER bass extension Hz (sub-bass)
        fw.BassExtensionHz.Should().BeLessThan(fc.BassExtensionHz);
    }

    [Fact] public void Aft_Tensor_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var f = AcousticFieldTensorDeriver.Derive(MakeEns("b-t"), D, E, N);
        var tampered = f with { RoomSizeMeters = f.RoomSizeMeters + 5.0 };
        AcousticFieldTensorDeriver.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact] public void Aft_Unsigned_Tensor_Refused()
    {
        if (!Active) return;
        var unsigned = EnsEmotionalTensorSigner.Assemble("b-u", 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var act = () => AcousticFieldTensorDeriver.Derive(unsigned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsAft}/tensor-unsigned*");
    }

    // ── E49 CCG env-gated ────────────────────────────────────────────
    [Fact] public void Ccg_Small_Drift_Ok()
    {
        if (!Active) return;
        var c = CulturalContinuityGovernor.Govern(
            NativityLane.N01Telugu, "b1", "b2",
            audioModeFrom: 0.5, audioModeTo: 0.55,
            vfxSymbolFrom: 0.3, vfxSymbolTo: 0.32,
            colorKelvinFrom: 5500, colorKelvinTo: 5600,
            pacingFrom: 0.5, pacingTo: 0.52,
            D, E, N);
        c.Verdict.Should().Be("ok");
        CulturalContinuityGovernor.Verify(c, E, N).Should().BeTrue();
    }

    [Fact] public void Ccg_Medium_Drift_Warn()
    {
        if (!Active) return;
        var c = CulturalContinuityGovernor.Govern(
            NativityLane.N02Hindi, "b1", "b2",
            audioModeFrom: 0.2, audioModeTo: 0.6, // 0.40 ≥ 0.30 warn
            vfxSymbolFrom: 0.3, vfxSymbolTo: 0.32,
            colorKelvinFrom: 5500, colorKelvinTo: 5600,
            pacingFrom: 0.5, pacingTo: 0.52,
            D, E, N);
        c.Verdict.Should().Be("warn");
        CulturalContinuityGovernor.Verify(c, E, N).Should().BeTrue();
    }

    [Fact] public void Ccg_Large_Drift_Veto()
    {
        if (!Active) return;
        var c = CulturalContinuityGovernor.Govern(
            NativityLane.N13Sanskrit, "b1", "b2",
            audioModeFrom: 0.1, audioModeTo: 0.9, // 0.80 ≥ 0.55 veto
            vfxSymbolFrom: 0.3, vfxSymbolTo: 0.32,
            colorKelvinFrom: 5500, colorKelvinTo: 5600,
            pacingFrom: 0.5, pacingTo: 0.52,
            D, E, N);
        c.Verdict.Should().Be("veto");
        CulturalContinuityGovernor.Verify(c, E, N).Should().BeTrue();
    }

    [Fact] public void Ccg_ColorK_Drift_Triggers_Veto()
    {
        if (!Active) return;
        var c = CulturalContinuityGovernor.Govern(
            NativityLane.N03Tamil, "b1", "b2",
            audioModeFrom: 0.5, audioModeTo: 0.52,
            vfxSymbolFrom: 0.3, vfxSymbolTo: 0.32,
            colorKelvinFrom: 3000, colorKelvinTo: 7000, // 4000K ≥ 3000 veto
            pacingFrom: 0.5, pacingTo: 0.52,
            D, E, N);
        c.Verdict.Should().Be("veto");
    }

    [Fact] public void Ccg_Verdict_Forgery_Breaks_Verify()
    {
        if (!Active) return;
        var c = CulturalContinuityGovernor.Govern(
            NativityLane.N01Telugu, "b1", "b2",
            audioModeFrom: 0.1, audioModeTo: 0.9, // would veto
            vfxSymbolFrom: 0.3, vfxSymbolTo: 0.32,
            colorKelvinFrom: 5500, colorKelvinTo: 5600,
            pacingFrom: 0.5, pacingTo: 0.52,
            D, E, N);
        var forged = c with { Verdict = "ok" };
        CulturalContinuityGovernor.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Ccg_Same_BeatId_Refused()
    {
        if (!Active) return;
        var act = () => CulturalContinuityGovernor.Govern(
            NativityLane.N01Telugu, "b1", "b1",
            0.5, 0.5, 0.5, 0.5, 5500, 5500, 0.5, 0.5, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCcg}/beat-from-equals-to*");
    }

    // ── E51 CRC env-gated ────────────────────────────────────────────
    [Fact] public void Crc_Iteration1_Verdict_Initial()
    {
        if (!Active) return;
        var s = CinematicReflectionCycle.Score("emit-1", 1, intentionScore: 0.8, observedScore: 0.5, previousObservedScore: 0.0, D, E, N);
        s.Verdict.Should().Be("initial");
        CinematicReflectionCycle.Verify(s, E, N).Should().BeTrue();
    }

    [Fact] public void Crc_Converged_Within_Epsilon()
    {
        if (!Active) return;
        var s = CinematicReflectionCycle.Score("emit-c", 2, intentionScore: 0.80, observedScore: 0.78, previousObservedScore: 0.50, D, E, N);
        s.Verdict.Should().Be("converged");
    }

    [Fact] public void Crc_Converging_Closer_To_Intention()
    {
        if (!Active) return;
        var s = CinematicReflectionCycle.Score("emit-cg", 2, intentionScore: 0.90, observedScore: 0.70, previousObservedScore: 0.40, D, E, N);
        s.Verdict.Should().Be("converging");
    }

    [Fact] public void Crc_Diverging_Farther_From_Intention()
    {
        if (!Active) return;
        var s = CinematicReflectionCycle.Score("emit-dv", 2, intentionScore: 0.90, observedScore: 0.30, previousObservedScore: 0.70, D, E, N);
        s.Verdict.Should().Be("diverging");
    }

    [Fact] public void Crc_Iteration_Over_Max_Refused()
    {
        if (!Active) return;
        var act = () => CinematicReflectionCycle.Score("emit-x", 4, 0.5, 0.5, 0.5, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCrc}/iteration-ordinal-oor:4*");
    }

    [Fact] public void Crc_Iteration1_NonZero_Prev_Refused()
    {
        if (!Active) return;
        var act = () => CinematicReflectionCycle.Score("emit-y", 1, 0.5, 0.5, 0.1, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{NsCrc}/iteration-1-must-have-zero-prev*");
    }

    [Fact] public void Crc_Verdict_Forgery_Breaks_Verify()
    {
        if (!Active) return;
        var s = CinematicReflectionCycle.Score("emit-fg", 2, 0.9, 0.3, 0.7, D, E, N); // diverging
        var forged = s with { Verdict = "converged" };
        CinematicReflectionCycle.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Crc_Determinism_Replay_ByteIdentical()
    {
        if (!Active) return;
        var a = CinematicReflectionCycle.Score("emit-det", 2, 0.8, 0.78, 0.5, D, E, N);
        var b = CinematicReflectionCycle.Score("emit-det", 2, 0.8, 0.78, 0.5, D, E, N);
        a.ScoreHashBlake2b.Should().Be(b.ScoreHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Crc_Three_Iteration_Convergence_Cycle()
    {
        if (!Active) return;
        // brother-targeted falsifying gate G6-E51: converges within 3 iterations
        var s1 = CinematicReflectionCycle.Score("emit-3", 1, 0.80, 0.40, 0.00, D, E, N);
        var s2 = CinematicReflectionCycle.Score("emit-3", 2, 0.80, 0.65, 0.40, D, E, N);
        var s3 = CinematicReflectionCycle.Score("emit-3", 3, 0.80, 0.78, 0.65, D, E, N);
        s1.Verdict.Should().Be("initial");
        s2.Verdict.Should().Be("converging");
        s3.Verdict.Should().Be("converged");
        new[]{s1,s2,s3}.All(s => CinematicReflectionCycle.Verify(s, E, N)).Should().BeTrue();
    }
}
