// Bharat Cinema OS · Tier 4.9 · NoIllusionAuditor lock gate.
//
// Env: RUN_NO_ILLUSION_AUDITOR_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.NoIllusionAuditor.V1;
using Xunit;

namespace StackDiscipline.NoIllusionAuditorLockGate;

public sealed class NoIllusionAuditorLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_NO_ILLUSION_AUDITOR_LOCK") == "1";

    private static string Hex64(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static NoIllusionAttestation Att(string charId, long beat, NoIllusionAttestationId id, bool ok)
        => NoIllusionAttestationSigner.Mint(charId, beat, id, ok,
            $"cinema.attest.noillusion.attestation/auto|{id}|{(ok ? "ok" : "fail")}",
            Hex64($"evidence|{charId}|{beat}|{id}"), D, E, N);

    private static IReadOnlyList<NoIllusionAttestation> AllEight(string c, long b, bool ok = true)
        => Enum.GetValues<NoIllusionAttestationId>()
               .OrderBy(v => (int)v)
               .Select(v => Att(c, b, v, ok))
               .ToList();

    // ---- ungated pins ----

    [Fact] public void Schemas_Pinned()
    {
        NoIllusionAttestation.SchemaTag.Should().Be("cinema.attest.noillusion.attestation.v1");
        NoIllusionAuditBundle .SchemaTag.Should().Be("cinema.attest.noillusion.bundle.v1");
        NoIllusionAuditBundle.RequiredAttestations.Should().Be(8);
    }

    [Fact] public void Namespaces_Pinned()
    {
        NoIllusionAttestationSigner.Ns.Should().Be("cinema.attest.noillusion.attestation");
        NoIllusionAuditor          .Ns.Should().Be("cinema.attest.noillusion.auditor");
    }

    [Fact] public void EightAttestations_Contiguous_From_1()
    {
        var vals = Enum.GetValues<NoIllusionAttestationId>().Select(v => (int)v).OrderBy(x => x).ToArray();
        vals.Should().Equal(1, 2, 3, 4, 5, 6, 7, 8);
    }

    // ---- env-gated ----

    [Fact] public void Attestation_MintVerify_RoundTrip()
    {
        if (!Active) return;
        var a = Att("krishna", 5, NoIllusionAttestationId.Speak, true);
        NoIllusionAttestationSigner.Verify(a, E, N).Should().BeTrue();
    }

    [Fact] public void Attestation_NoNsPrefix_Rejected()
    {
        if (!Active) return;
        Action act = () => NoIllusionAttestationSigner.Mint("c", 1, NoIllusionAttestationId.Act,
            true, "bad-reason-no-ns", Hex64("e"), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*proof-reason-missing-ns*");
    }

    [Fact] public void Attestation_BadEvidenceLen_Rejected()
    {
        if (!Active) return;
        Action act = () => NoIllusionAttestationSigner.Mint("c", 1, NoIllusionAttestationId.Act,
            true, "cinema.attest.noillusion.attestation/ok", "ABCD", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*evidence-hex-len*");
    }

    [Fact] public void Auditor_AllEight_AllOk_AllSatisfiedTrue_VerifyTrue()
    {
        if (!Active) return;
        var b = NoIllusionAuditor.Audit("krishna", 11, AllEight("krishna", 11, ok: true), D, E, N, E);
        b.AllSatisfied.Should().BeTrue();
        NoIllusionAuditor.Verify(b, E, N).Should().BeTrue();
    }

    [Fact] public void Auditor_OneAttestation_Fail_AllSatisfiedFalse()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11).ToList();
        atts[2] = Att("krishna", 11, NoIllusionAttestationId.Speak, ok: false);
        var b = NoIllusionAuditor.Audit("krishna", 11, atts, D, E, N, E);
        b.AllSatisfied.Should().BeFalse(); // fail-closed downstream
    }

    [Fact] public void Auditor_Missing_Attestation_Rejected()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11).Take(7).ToList();
        Action act = () => NoIllusionAuditor.Audit("krishna", 11, atts, D, E, N, E);
        act.Should().Throw<InvalidOperationException>().WithMessage("*attestation-count-not-8*");
    }

    [Fact] public void Auditor_OutOfOrder_Rejected()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11).ToList();
        // swap positions 0 and 1
        (atts[0], atts[1]) = (atts[1], atts[0]);
        Action act = () => NoIllusionAuditor.Audit("krishna", 11, atts, D, E, N, E);
        act.Should().Throw<InvalidOperationException>().WithMessage("*ordinal-not-ascending*");
    }

    [Fact] public void Auditor_CharacterMismatch_Rejected()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11).ToList();
        atts[3] = Att("arjuna", 11, NoIllusionAttestationId.Breathe, true);
        Action act = () => NoIllusionAuditor.Audit("krishna", 11, atts, D, E, N, E);
        act.Should().Throw<InvalidOperationException>().WithMessage("*character-mismatch*");
    }

    [Fact] public void Auditor_BeatMismatch_Rejected()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11).ToList();
        atts[4] = Att("krishna", 99, NoIllusionAttestationId.React, true);
        Action act = () => NoIllusionAuditor.Audit("krishna", 11, atts, D, E, N, E);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beat-mismatch*");
    }

    [Fact] public void Auditor_TamperedAttestation_Rejected()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11).ToList();
        var a3 = atts[3];
        atts[3] = a3 with { Satisfied = !a3.Satisfied }; // sig now stale
        Action act = () => NoIllusionAuditor.Audit("krishna", 11, atts, D, E, N, E);
        act.Should().Throw<InvalidOperationException>().WithMessage("*attestation-bad-sig*");
    }

    [Fact] public void Auditor_Bundle_AllSatisfiedFlag_ForgeryRejected()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11, ok: true).ToList();
        atts[3] = Att("krishna", 11, NoIllusionAttestationId.Breathe, ok: false);
        var b = NoIllusionAuditor.Audit("krishna", 11, atts, D, E, N, E);
        var forged = b with { AllSatisfied = true };
        NoIllusionAuditor.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Auditor_BundleTamper_BreaksVerify()
    {
        if (!Active) return;
        var b = NoIllusionAuditor.Audit("krishna", 11, AllEight("krishna", 11, true), D, E, N, E);
        var bad = b with { BundleHashBlake2bHex = new string('0', 64) };
        NoIllusionAuditor.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Auditor_All8_Independent_ProofReasonsHaveNs()
    {
        if (!Active) return;
        var atts = AllEight("krishna", 11);
        foreach (var a in atts)
            a.ProofReason.Should().StartWith("cinema.attest.noillusion.attestation");
    }
}
