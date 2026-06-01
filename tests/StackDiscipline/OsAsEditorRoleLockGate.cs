// Bharat Cinema OS · Tier 4.8 · OsAsEditor role lock gate.
//
// Env: RUN_OS_EDITOR_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.OsAsEditor.V1;
using Xunit;

namespace StackDiscipline.OsEditorLockGate;

public sealed class OsAsEditorRoleLockGate
{
    // OS RSA key:
    private static readonly BigInteger OsD = 2753, OsE = 17, OsN = 3233;
    // Operator (brother) RSA key (separate textbook triple — different N):
    //   N = 11*31 = 341, phi = 10*30 = 300; pick e = 7, d s.t. 7d≡1 mod 300 → d=43.
    private static readonly BigInteger OpD = 43, OpE = 7, OpN = 341;

    private static bool Active => Environment.GetEnvironmentVariable("RUN_OS_EDITOR_LOCK") == "1";

    private static readonly string[] SampleReason = new[]
    {
        "cinema.editor.proposal/scene-pacing-soft",
        "cinema.editor.proposal/pressure-field-stale",
        "cinema.editor.proposal/counterfactual=keep|score=0.42",
    };

    // ---- ungated pins ----

    [Fact] public void Schemas_Pinned()
    {
        OsEditorProposal.SchemaTag.Should().Be("cinema.editor.proposal.v1");
        OsEditorProposal.MinReasonTraceCount.Should().Be(3);
    }

    [Fact] public void Namespaces_Pinned()
    {
        OsEditorProposalSigner.Ns.Should().Be("cinema.editor.proposal");
        OsEditorApplier       .Ns.Should().Be("cinema.editor.applier");
    }

    [Fact] public void FiveVerdicts_Contiguous_From_1()
    {
        var vals = Enum.GetValues<OsEditorVerdict>().Select(v => (int)v).OrderBy(x => x).ToArray();
        vals.Should().Equal(1, 2, 3, 4, 5);
    }

    // ---- env-gated facts ----

    [Fact] public void Propose_Keep_Verify_RoundTrip()
    {
        if (!Active) return;
        var p = OsEditorProposalSigner.Propose(
            beatIndex: 7, verdict: OsEditorVerdict.Keep,
            tightenDeltaMs: 0, currentDurationMs: 1200, declaredFloorMs: 800,
            reasonTrace: SampleReason, d: OsD, eExp: OsE, n: OsN);
        OsEditorProposalSigner.Verify(p, OsE, OsN).Should().BeTrue();
        p.OperatorApproved.Should().BeFalse(); // starts un-approved
    }

    [Fact] public void Propose_NeverAutoApplied_DefaultUnApproved()
    {
        if (!Active) return;
        var p = OsEditorProposalSigner.Propose(1, OsEditorVerdict.FlagForBrother,
            0, 1000, 500, SampleReason, OsD, OsE, OsN);
        p.OperatorApproved.Should().BeFalse();
        p.OperatorSignatureHex.Should().BeEmpty();
    }

    [Fact] public void Tighten_NegativeDelta_Rejected_Sacred_D2_Rule()
    {
        if (!Active) return;
        Action act = () => OsEditorProposalSigner.Propose(
            1, OsEditorVerdict.Tighten, -50, 1000, 500, SampleReason, OsD, OsE, OsN);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tighten-delta-not-positive*");
    }

    [Fact] public void Tighten_BreachingFloor_Rejected_Sacred_D2_Rule()
    {
        if (!Active) return;
        Action act = () => OsEditorProposalSigner.Propose(
            1, OsEditorVerdict.Tighten, 600, 1000, 500, SampleReason, OsD, OsE, OsN);
        // 1000-600=400 < floor 500 → rejected
        act.Should().Throw<InvalidOperationException>().WithMessage("*tighten-breaches-floor*");
    }

    [Fact] public void Extend_NegativeDelta_Rejected()
    {
        if (!Active) return;
        Action act = () => OsEditorProposalSigner.Propose(
            1, OsEditorVerdict.Extend, -10, 1000, 500, SampleReason, OsD, OsE, OsN);
        act.Should().Throw<InvalidOperationException>().WithMessage("*extend-delta-not-positive*");
    }

    [Fact] public void NonTimeVerdict_WithNonZeroDelta_Rejected()
    {
        if (!Active) return;
        Action act = () => OsEditorProposalSigner.Propose(
            1, OsEditorVerdict.Reinvent, 50, 1000, 500, SampleReason, OsD, OsE, OsN);
        act.Should().Throw<InvalidOperationException>().WithMessage("*non-time-verdict-with-delta*");
    }

    [Fact] public void ReasonTrace_TooFew_Rejected()
    {
        if (!Active) return;
        Action act = () => OsEditorProposalSigner.Propose(
            1, OsEditorVerdict.Keep, 0, 1000, 500,
            new[] { "only-one", "only-two" }, OsD, OsE, OsN);
        act.Should().Throw<InvalidOperationException>().WithMessage("*reason-trace-too-few*");
    }

    [Fact] public void Apply_Without_OperatorSignature_Refused()
    {
        if (!Active) return;
        var p = OsEditorProposalSigner.Propose(1, OsEditorVerdict.Keep, 0, 1000, 500, SampleReason, OsD, OsE, OsN);
        var applied = OsEditorApplier.Apply(p, "", OsE, OsN, OpE, OpN, OsD);
        applied.Should().BeNull();
    }

    [Fact] public void Apply_With_Valid_OperatorSignature_Succeeds_And_VerifyApplied_True()
    {
        if (!Active) return;
        var p = OsEditorProposalSigner.Propose(1, OsEditorVerdict.Tighten, 100, 1000, 500, SampleReason, OsD, OsE, OsN);
        var opSig = OsEditorApplier.SignApproval(p.ContentIdBlake2bHex, OpD, OpN);
        var applied = OsEditorApplier.Apply(p, opSig, OsE, OsN, OpE, OpN, OsD);
        applied.Should().NotBeNull();
        applied!.OperatorApproved.Should().BeTrue();
        OsEditorApplier.VerifyApplied(applied, OsE, OsN, OpE, OpN).Should().BeTrue();
    }

    [Fact] public void Apply_With_Forged_OperatorSignature_Refused()
    {
        if (!Active) return;
        var p = OsEditorProposalSigner.Propose(1, OsEditorVerdict.Keep, 0, 1000, 500, SampleReason, OsD, OsE, OsN);
        // Random sig hex that doesn't satisfy the operator equation.
        var applied = OsEditorApplier.Apply(p, "1A2B3C", OsE, OsN, OpE, OpN, OsD);
        applied.Should().BeNull();
    }

    [Fact] public void Apply_With_Signature_From_DifferentProposal_Refused()
    {
        if (!Active) return;
        var p1 = OsEditorProposalSigner.Propose(1, OsEditorVerdict.Keep, 0, 1000, 500, SampleReason, OsD, OsE, OsN);
        var p2 = OsEditorProposalSigner.Propose(2, OsEditorVerdict.Keep, 0, 1000, 500, SampleReason, OsD, OsE, OsN);
        var sigForP1 = OsEditorApplier.SignApproval(p1.ContentIdBlake2bHex, OpD, OpN);
        var applied = OsEditorApplier.Apply(p2, sigForP1, OsE, OsN, OpE, OpN, OsD);
        applied.Should().BeNull(); // sig was for p1's content-id
    }

    [Fact] public void Forged_Approval_Flag_Without_Resigning_Breaks_VerifyApplied()
    {
        if (!Active) return;
        var p = OsEditorProposalSigner.Propose(1, OsEditorVerdict.Keep, 0, 1000, 500, SampleReason, OsD, OsE, OsN);
        // Naive forgery: flip flag but keep old hash/sig — VerifyApplied
        // re-derives the proposal hash with the new approved=true field,
        // so the stored hash won't match.
        var forged = p with { OperatorApproved = true, OperatorSignatureHex = "ABCD" };
        OsEditorApplier.VerifyApplied(forged, OsE, OsN, OpE, OpN).Should().BeFalse();
    }

    [Fact] public void NegativeBeat_Rejected_AtPropose()
    {
        if (!Active) return;
        Action act = () => OsEditorProposalSigner.Propose(-1, OsEditorVerdict.Keep, 0, 1000, 500, SampleReason, OsD, OsE, OsN);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beat-negative*");
    }

    [Fact] public void CurrentDurationBelowFloor_Rejected_AtPropose()
    {
        if (!Active) return;
        Action act = () => OsEditorProposalSigner.Propose(1, OsEditorVerdict.Keep, 0, 100, 500, SampleReason, OsD, OsE, OsN);
        act.Should().Throw<InvalidOperationException>().WithMessage("*current-below-floor*");
    }
}
