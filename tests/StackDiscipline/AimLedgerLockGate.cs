// Bharat Cinema OS · Tier 2.3 · PCDU AIM ledger lock gate.
//
// 14 facts. 2 ungated structural pins (G-PCDU-A-1/2). Rest gated
// on RUN_PCDU_AIM_LEDGER_LOCK=1.
//
// Reason-trace Ns = "pcdu.aim.ledger.lock".

namespace StackDiscipline.PcduAim;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

public sealed class AimLedgerLockGate
{
    public const string Ns      = "pcdu.aim.ledger.lock";
    public const string EnvFlag = "RUN_PCDU_AIM_LEDGER_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static AimClaimReceipt MintFixture(int id, string status, string? evidence = null)
    {
        var ev = evidence ?? (status == AimClaimReceipt.StatusPending
            ? ""
            : $"evidence-hash-claim-{id:D2}");
        return AimLedgerSigner.MintClaim(
            claimId: id,
            description: $"AIM claim {id} description",
            falsifyingGate: $"AIM claim {id} falsifying gate",
            status: status,
            evidenceReceiptHash: ev,
            d: D, eExp: E, n: N);
    }

    private static List<AimClaimReceipt> TwelvePassing()
        => Enumerable.Range(1, 12)
            .Select(i => MintFixture(i, AimClaimReceipt.StatusPassing))
            .ToList();

    // ─── G-PCDU-A-1 (ungated): pins ──────────────────────────────────
    [Fact]
    public void G_PCDU_A_1_pins()
    {
        EnvFlag.Should().Be("RUN_PCDU_AIM_LEDGER_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("pcdu.aim.ledger.lock", Reason("ns-renamed"));
        AimLedgerSigner.NsClaim.Should().Be("rcos.pcdu.aim.claim",
            Reason("claim-ns-renamed"));
        AimLedgerSigner.NsLedger.Should().Be("rcos.pcdu.aim.ledger",
            Reason("ledger-ns-renamed"));
        AimClaimReceipt.SchemaTag.Should().Be("rcos.pcdu.aim.claim.v1",
            Reason("claim-schema-renamed"));
        AimLedgerBundle.SchemaTag.Should().Be("rcos.pcdu.aim.ledger.v1",
            Reason("ledger-schema-renamed"));
        AimLedgerBundle.ExpectedClaimCount.Should().Be(12,
            Reason("claim-count-must-be-12"));
        AimLedgerBundle.DeployGateThreshold.Should().Be(10,
            Reason("deploy-gate-threshold-must-be-10"));
    }

    // ─── G-PCDU-A-2 (ungated): Reason() echoes Ns ────────────────────
    [Fact]
    public void G_PCDU_A_2_reason_echoes_ns()
    {
        AimLedgerSigner.ReasonClaim("x").Should().StartWith("rcos.pcdu.aim.claim|");
        AimLedgerSigner.ReasonLedger("x").Should().StartWith("rcos.pcdu.aim.ledger|");
    }

    // ─── G-PCDU-A-3: passing claim mints + verifies ──────────────────
    [Fact]
    public void G_PCDU_A_3_passing_claim_mints_and_verifies()
    {
        if (!Active) return;
        var c = MintFixture(1, AimClaimReceipt.StatusPassing);
        c.Schema.Should().Be(AimClaimReceipt.SchemaTag);
        c.ClaimId.Should().Be(1);
        c.Status.Should().Be(AimClaimReceipt.StatusPassing);
        c.ClaimHashBlake2b.Should().NotBeNullOrWhiteSpace();
        c.SignatureHex.Should().NotBeNullOrWhiteSpace();
        AimLedgerSigner.VerifyClaim(c, E, N).Should().BeTrue();
    }

    // ─── G-PCDU-A-4: pending claim has no evidence ──────────────────
    [Fact]
    public void G_PCDU_A_4_pending_claim_must_have_no_evidence()
    {
        if (!Active) return;
        var c = MintFixture(2, AimClaimReceipt.StatusPending);
        c.EvidenceReceiptHash.Should().BeEmpty();
        AimLedgerSigner.VerifyClaim(c, E, N).Should().BeTrue();
    }

    // ─── G-PCDU-A-5: pending-with-evidence rejected ─────────────────
    [Fact]
    public void G_PCDU_A_5_pending_with_evidence_rejected()
    {
        if (!Active) return;
        Action act = () => MintFixture(
            3, AimClaimReceipt.StatusPending, evidence: "evidence-leak");
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*pending-must-have-no-evidence*");
    }

    // ─── G-PCDU-A-6: passing-without-evidence rejected ──────────────
    [Fact]
    public void G_PCDU_A_6_passing_without_evidence_rejected()
    {
        if (!Active) return;
        Action act = () => MintFixture(
            4, AimClaimReceipt.StatusPassing, evidence: "");
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*passing-missing-evidence*");
    }

    // ─── G-PCDU-A-7: claim id out of range rejected ─────────────────
    [Fact]
    public void G_PCDU_A_7_claim_id_out_of_range_rejected()
    {
        if (!Active) return;
        Action zero = () => MintFixture(0, AimClaimReceipt.StatusPending);
        Action thirteen = () => MintFixture(13, AimClaimReceipt.StatusPending);
        zero.Should().Throw<InvalidOperationException>()
            .WithMessage("*claim-id-out-of-range:0*");
        thirteen.Should().Throw<InvalidOperationException>()
                .WithMessage("*claim-id-out-of-range:13*");
    }

    // ─── G-PCDU-A-8: invalid status rejected ─────────────────────────
    [Fact]
    public void G_PCDU_A_8_invalid_status_rejected()
    {
        if (!Active) return;
        Action act = () => AimLedgerSigner.MintClaim(
            claimId: 5,
            description: "x", falsifyingGate: "y",
            status: "MAYBE", evidenceReceiptHash: "ev",
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*status-invalid:MAYBE*");
    }

    // ─── G-PCDU-A-9: tampered claim fails verify ────────────────────
    [Fact]
    public void G_PCDU_A_9_tampered_claim_fails_verify()
    {
        if (!Active) return;
        var c = MintFixture(6, AimClaimReceipt.StatusPassing);
        var tampered = c with { Description = "TAMPERED" };
        AimLedgerSigner.VerifyClaim(tampered, E, N).Should().BeFalse();
    }

    // ─── G-PCDU-A-10: ledger of 12 passing claims verifies ──────────
    [Fact]
    public void G_PCDU_A_10_ledger_12_passing_verifies()
    {
        if (!Active) return;
        var ledger = AimLedgerSigner.MintLedger(TwelvePassing(), D, E, N);
        ledger.Schema.Should().Be(AimLedgerBundle.SchemaTag);
        ledger.Claims.Should().HaveCount(12);
        ledger.PassingCount.Should().Be(12);
        ledger.FailingCount.Should().Be(0);
        ledger.PendingCount.Should().Be(0);
        ledger.DeployGatePass.Should().BeTrue();
        AimLedgerSigner.VerifyLedger(ledger, E, N).Should().BeTrue();
    }

    // ─── G-PCDU-A-11: deploy gate flips at 10 passing ───────────────
    [Fact]
    public void G_PCDU_A_11_deploy_gate_flips_at_10_passing()
    {
        if (!Active) return;
        // 10 passing + 2 pending → DeployGatePass = true.
        var claims = new List<AimClaimReceipt>();
        for (var i = 1; i <= 10; i++)
            claims.Add(MintFixture(i, AimClaimReceipt.StatusPassing));
        for (var i = 11; i <= 12; i++)
            claims.Add(MintFixture(i, AimClaimReceipt.StatusPending));
        var ledger10 = AimLedgerSigner.MintLedger(claims, D, E, N);
        ledger10.DeployGatePass.Should().BeTrue(Reason("10-passing-must-flip-gate"));

        // 9 passing + 3 pending → DeployGatePass = false.
        var claims9 = new List<AimClaimReceipt>();
        for (var i = 1; i <= 9; i++)
            claims9.Add(MintFixture(i, AimClaimReceipt.StatusPassing));
        for (var i = 10; i <= 12; i++)
            claims9.Add(MintFixture(i, AimClaimReceipt.StatusPending));
        var ledger9 = AimLedgerSigner.MintLedger(claims9, D, E, N);
        ledger9.DeployGatePass.Should().BeFalse(Reason("9-passing-must-not-flip-gate"));
    }

    // ─── G-PCDU-A-12: ledger refuses wrong claim count ──────────────
    [Fact]
    public void G_PCDU_A_12_ledger_refuses_wrong_claim_count()
    {
        if (!Active) return;
        Action act = () => AimLedgerSigner.MintLedger(
            new[] { MintFixture(1, AimClaimReceipt.StatusPending) }, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*claim-count-must-be-12:1*");
    }

    // ─── G-PCDU-A-13: ledger refuses out-of-order claims ────────────
    [Fact]
    public void G_PCDU_A_13_ledger_refuses_out_of_order_claims()
    {
        if (!Active) return;
        var claims = TwelvePassing();
        // Swap positions 1 and 2.
        (claims[0], claims[1]) = (claims[1], claims[0]);
        Action act = () => AimLedgerSigner.MintLedger(claims, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*claim-order-violation*");
    }

    // ─── G-PCDU-A-14: determinism — byte-identical ledger ───────────
    [Fact]
    public void G_PCDU_A_14_ledger_mint_is_deterministic()
    {
        if (!Active) return;
        var ledger1 = AimLedgerSigner.MintLedger(TwelvePassing(), D, E, N);
        var ledger2 = AimLedgerSigner.MintLedger(TwelvePassing(), D, E, N);
        ledger1.MasterHashBlake2b.Should().Be(ledger2.MasterHashBlake2b);
        ledger1.SignatureHex.Should().Be(ledger2.SignatureHex);
    }
}
