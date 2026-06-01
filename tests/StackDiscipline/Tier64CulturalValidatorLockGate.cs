// Bharat Cinema OS · Tier 6.4-extension / Cultural-Lane Fidelity Validator lock gate.
// Env: RUN_TIER6_4_CULTURAL_VALIDATOR_LOCK=1
// (Class name uses "CulturalValidator" — no "live" substring.)

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Runtime.Cultural.V1;
using Xunit;

namespace StackDiscipline.Tier64CulturalValidatorLockGate;

public sealed class Tier64CulturalValidatorLockGate
{
    private const string Ns = "runtime.cultural.lane.validator";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_4_CULTURAL_VALIDATOR_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    private static CulturalLaneFidelityRubric Rubric() =>
        CulturalLaneFidelityRubricSigner.MintCanonical(D, N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Verdict_Pinned() =>
        CulturalLaneFidelityVerdict.SchemaTag.Should().Be("runtime.cultural.lane.verdict.v1");
    [Fact] public void Ns_Pinned() =>
        CulturalLaneFidelityValidator.Ns.Should().Be(Ns);
    [Fact] public void Verdicts_Pinned() =>
        CulturalLaneFidelityVerdict.ValidVerdicts.Should().BeEquivalentTo(new[]{"ok","warn","veto"});
    [Fact] public void WarnBand_Pinned() =>
        CulturalLaneFidelityValidator.WarnBand.Should().Be(0.10);
    [Fact] public void MelancholyWarnBand_Pinned() =>
        CulturalLaneFidelityValidator.MelancholyWarnBand.Should().Be(0.05);
    [Fact] public void BeatKind_Tags_Pinned()
    {
        CulturalBeatKind.Bhakti.Tag().Should().Be("bhakti");
        CulturalBeatKind.Romance.Tag().Should().Be("romance");
        CulturalBeatKind.Melancholy.Tag().Should().Be("melancholy");
        CulturalBeatKind.Other.Tag().Should().Be("other");
    }

    // ── env-gated ───────────────────────────────────────────────────
    [Fact] public void Telugu_Bhakti_PassesAt_Divinity_07()
    {
        if (!Active) return;
        var t = MakeEns("b-bhakti-pass", divinity: 0.7);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        v.Verdict.Should().Be("ok");
        v.BreachMagnitude.Should().Be(0.0);
        CulturalLaneFidelityValidator.Verify(v, E, N).Should().BeTrue();
    }

    [Fact] public void Telugu_Bhakti_WarnsAt_Divinity_60()
    {
        if (!Active) return;
        // Telugu floor=0.55, warnBand=0.10 → warn when divinity ∈ [0.55, 0.65)
        var t = MakeEns("b-bhakti-warn", divinity: 0.60);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        v.Verdict.Should().Be("warn");
        v.BreachMagnitude.Should().BeGreaterThan(0.0);
    }

    [Fact] public void Telugu_Bhakti_VetoesAt_Divinity_20()
    {
        if (!Active) return;
        var t = MakeEns("b-bhakti-veto", divinity: 0.20);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        v.Verdict.Should().Be("veto");
        v.BreachMagnitude.Should().BeApproximately(0.35, 1e-9); // 0.55 - 0.20
    }

    [Fact] public void English_Bhakti_PassesAt_Divinity_50_But_Telugu_Vetoes()
    {
        if (!Active) return;
        // EnglishIN floor=0.30 (+0.10 warnBand) → 0.50 is ok. Telugu floor=0.55 → 0.50 vetoes.
        var t = MakeEns("b-cross", divinity: 0.50);
        var vEn = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N12EnglishIN, CulturalBeatKind.Bhakti, D, E, N);
        var vTe = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu,    CulturalBeatKind.Bhakti, D, E, N);
        vEn.Verdict.Should().Be("ok");
        vTe.Verdict.Should().Be("veto");
    }

    [Fact] public void Romance_VetoesAt_Intimacy_30_Default_Lane()
    {
        if (!Active) return;
        // Default romance floor=0.50, warnBand=0.10
        var t = MakeEns("b-rom-veto", intimacy: 0.30);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N02Hindi, CulturalBeatKind.Romance, D, E, N);
        v.Verdict.Should().Be("veto");
    }

    [Fact] public void Melancholy_VetoesAbove_Telugu_Ceiling_085()
    {
        if (!Active) return;
        // Default melancholy ceiling=0.85, warnBand=0.05
        var t = MakeEns("b-mel-veto", grief: 0.90);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Melancholy, D, E, N);
        v.Verdict.Should().Be("veto");
    }

    [Fact] public void Melancholy_Bengali_Tolerates_Grief_090()
    {
        if (!Active) return;
        // Bengali ceiling=0.95 → grief 0.90 is ok (below ceiling-warnBand=0.90).
        var t = MakeEns("b-mel-bn", grief: 0.90);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N07Bengali, CulturalBeatKind.Melancholy, D, E, N);
        v.Verdict.Should().NotBe("veto");
    }

    [Fact] public void Other_BeatKind_Always_Ok()
    {
        if (!Active) return;
        var t = MakeEns("b-other", divinity: 0.0, intimacy: 0.0, grief: 0.99);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Other, D, E, N);
        v.Verdict.Should().Be("ok");
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var t = MakeEns("b-det", divinity: 0.7);
        var a = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        var b = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        a.VerdictHashBlake2b.Should().Be(b.VerdictHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Unsigned_Rubric_Refused()
    {
        if (!Active) return;
        var r = Rubric() with { RubricHashBlake2b = new string('0', 64) };
        var t = MakeEns("b-bad-r", divinity: 0.7);
        var act = () => CulturalLaneFidelityValidator.Validate(r, t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/rubric-unverified*");
    }

    [Fact] public void Unsigned_Tensor_Refused()
    {
        if (!Active) return;
        var unsigned = EnsEmotionalTensorSigner.Assemble("b-bad-t", 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var act = () => CulturalLaneFidelityValidator.Validate(Rubric(), unsigned, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/tensor-unsigned*");
    }

    [Fact] public void Tamper_Verdict_Breaks_Verify()
    {
        if (!Active) return;
        var t = MakeEns("b-tmp", divinity: 0.7);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        var bad = v with { Verdict = "veto" };
        CulturalLaneFidelityValidator.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_BreachMagnitude_Breaks_Verify()
    {
        if (!Active) return;
        var t = MakeEns("b-tmp2", divinity: 0.20);
        var v = CulturalLaneFidelityValidator.Validate(Rubric(), t, NativityLane.N01Telugu, CulturalBeatKind.Bhakti, D, E, N);
        var bad = v with { BreachMagnitude = v.BreachMagnitude + 0.01 };
        CulturalLaneFidelityValidator.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void All_17_Lanes_Validate_Without_Error()
    {
        if (!Active) return;
        var rubric = Rubric();
        var t = MakeEns("b-sweep", divinity: 0.65, intimacy: 0.55, grief: 0.5);
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            foreach (var kind in Enum.GetValues<CulturalBeatKind>())
            {
                var v = CulturalLaneFidelityValidator.Validate(rubric, t, lane, kind, D, E, N);
                CulturalLaneFidelityValidator.Verify(v, E, N).Should().BeTrue($"lane {lane} kind {kind}");
                CulturalLaneFidelityVerdict.ValidVerdicts.Should().Contain(v.Verdict);
            }
        }
    }
}
