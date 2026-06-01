// Bharat Cinema OS · N4 · Privacy-Budgeted Nativity Lock Gate.
//
// Rung N4 of the pre-Film#1 innovation ladder. Locked plan at
// src/MyBrotherMemory/N4_LOCKED_PLAN_2026_05_24.md. Source:
// §7 of BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md:
//
//   "Each of the 17 nativity lanes consumes a cultural-fidelity
//    budget so the system cannot fake nativity beyond the
//    data-licence scope it has for that lane."
//
// Twelve falsifying contracts G-N4-1..G-N4-12.
// Env: RUN_N4_LOCK=1. Reason-trace Ns: "n4.nativity.budget.lock".
// Charter RSA triple: D=2753, E=17, N=3233.

namespace StackDiscipline.N4;

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Nativity.V1.Budget;
using Xunit;

public sealed class NativityBudgetLockGate
{
    public const string Ns      = "n4.nativity.budget.lock";
    public const string EnvFlag = "RUN_N4_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Lane       = "N03";
    private const string LaneAlt    = "N13";
    private const string PlanHashA  = "1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a";
    private const string PlanHashB  = "2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b";
    private const string PlanHashC  = "3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c";
    private const string Rationale  = "n4-ladder-rank-3";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static CulturalFidelityLicense SignedLicense(string lane = Lane, int capBp = 6000) =>
        CulturalFidelityLicenseSigner.Sign(
            CulturalFidelityLicenseSigner.Assemble(lane, capBp), D, E, N);

    private static NativityBudgetSpend SignedSpend(string lane, string planHash, int amountBp, string rationale = Rationale) =>
        NativityBudgetSpendSigner.Sign(
            NativityBudgetSpendSigner.Assemble(lane, planHash, amountBp, rationale), D, E, N);

    private static NativityBudgetLedger EmptyLedger(CulturalFidelityLicense license) =>
        NativityBudgetLedgerSigner.Empty(license, D, E, N);

    // ─── G-N4-1 : pins ────────────────────────────────────────────────
    [Fact(DisplayName = "G-N4-1 namespaces + schema tags + env flag pinned")]
    public void G_N4_1_pins()
    {
        EnvFlag.Should().Be("RUN_N4_LOCK", $"{Ns}|env-flag-rename-forbidden");
        Ns.Should().Be("n4.nativity.budget.lock", $"{Ns}|ns-rename-forbidden");

        CulturalFidelityLicense.SchemaTag.Should().Be("cinema.nativity.license.v1", $"{Ns}|license-schema-drift");
        NativityBudgetSpend.SchemaTag.Should().Be("cinema.nativity.budget.spend.v1", $"{Ns}|spend-schema-drift");
        NativityBudgetLedger.SchemaTag.Should().Be("cinema.nativity.budget.ledger.v1", $"{Ns}|ledger-schema-drift");

        CulturalFidelityLicenseSigner.Ns.Should().Be("cinema.nativity.license", $"{Ns}|license-signer-ns-drift");
        NativityBudgetSpendSigner.Ns.Should().Be("cinema.nativity.budget.spend", $"{Ns}|spend-signer-ns-drift");
        NativityBudgetLedgerSigner.Ns.Should().Be("cinema.nativity.budget.ledger", $"{Ns}|ledger-signer-ns-drift");
        NativityBudgetGate.Ns.Should().Be("cinema.nativity.budget.gate", $"{Ns}|gate-ns-drift");
    }

    // ─── G-N4-2 : License sign+verify roundtrip ───────────────────────
    [Fact(DisplayName = "G-N4-2 CulturalFidelityLicenseSigner sign+verify roundtrip green")]
    public void G_N4_2_license_roundtrip()
    {
        if (!Active) return;
        var lic = SignedLicense();
        lic.Schema.Should().Be(CulturalFidelityLicense.SchemaTag);
        lic.LicenseHashBlake2b.Should().NotBeNullOrEmpty();
        lic.SignatureHex.Should().NotBeNullOrEmpty();
        CulturalFidelityLicenseSigner.Verify(lic, E, N).Should().BeTrue($"{Ns}|license-verify-failed");
    }

    // ─── G-N4-3 : Spend sign+verify + plan-hash binding ───────────────
    [Fact(DisplayName = "G-N4-3 NativityBudgetSpendSigner roundtrip + binds plan-hash byte-for-byte")]
    public void G_N4_3_spend_roundtrip_binds_plan_hash()
    {
        if (!Active) return;
        var spend = SignedSpend(Lane, PlanHashA, 100);
        spend.PlanHashBlake2b.Should().Be(PlanHashA, $"{Ns}|spend-plan-hash-not-bound");
        spend.SpendHashBlake2b.Should().NotBeNullOrEmpty();
        NativityBudgetSpendSigner.Verify(spend, E, N).Should().BeTrue($"{Ns}|spend-verify-failed");
    }

    // ─── G-N4-4 : Empty ledger deterministic + bound to license ───────
    [Fact(DisplayName = "G-N4-4 Empty(license) is signed, deterministic, bound to license hash")]
    public void G_N4_4_empty_ledger()
    {
        if (!Active) return;
        var lic = SignedLicense();
        var a = EmptyLedger(lic);
        var b = EmptyLedger(lic);

        a.NativityLaneTag.Should().Be(lic.NativityLaneTag);
        a.LicenseHashBlake2b.Should().Be(lic.LicenseHashBlake2b, $"{Ns}|empty-ledger-not-bound-to-license");
        a.TotalSpentBp.Should().Be(0);
        a.AcceptedSpendHashesBlake2b.Should().BeEmpty();
        NativityBudgetLedgerSigner.Verify(a, E, N).Should().BeTrue($"{Ns}|empty-ledger-verify-failed");

        a.LedgerHashBlake2b.Should().Be(b.LedgerHashBlake2b, $"{Ns}|empty-ledger-non-deterministic");
        a.SignatureHex.Should().Be(b.SignatureHex, $"{Ns}|empty-ledger-signature-non-deterministic");
    }

    // ─── G-N4-5 : Gate refuses tampered license ───────────────────────
    [Fact(DisplayName = "G-N4-5 Gate REFUSES tampered license ('fidelity-violation')")]
    public void G_N4_5_gate_refuses_tampered_license()
    {
        if (!Active) return;
        var lic   = SignedLicense();
        var led   = EmptyLedger(lic);
        var spend = SignedSpend(Lane, PlanHashA, 100);
        var tamperedLic = lic with { LicensedFidelityBp = lic.LicensedFidelityBp + 1 };
        FluentActions.Invoking(() => NativityBudgetGate.Authorize(tamperedLic, led, spend, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.nativity.budget|fidelity-violation", $"{Ns}|wrong-refusal-reason");
    }

    // ─── G-N4-6 : Gate refuses tampered spend ─────────────────────────
    [Fact(DisplayName = "G-N4-6 Gate REFUSES tampered spend ('fidelity-violation')")]
    public void G_N4_6_gate_refuses_tampered_spend()
    {
        if (!Active) return;
        var lic   = SignedLicense();
        var led   = EmptyLedger(lic);
        var spend = SignedSpend(Lane, PlanHashA, 100);
        var tamperedSpend = spend with { FidelitySpentBp = spend.FidelitySpentBp + 1 };
        FluentActions.Invoking(() => NativityBudgetGate.Authorize(lic, led, tamperedSpend, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.nativity.budget|fidelity-violation");
    }

    // ─── G-N4-7 : Gate refuses lane-tag mismatch ──────────────────────
    [Fact(DisplayName = "G-N4-7 Gate REFUSES spend whose lane != license lane ('fidelity-violation')")]
    public void G_N4_7_gate_refuses_lane_mismatch()
    {
        if (!Active) return;
        var lic   = SignedLicense(Lane);
        var led   = EmptyLedger(lic);
        var spend = SignedSpend(LaneAlt, PlanHashA, 100);
        FluentActions.Invoking(() => NativityBudgetGate.Authorize(lic, led, spend, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.nativity.budget|fidelity-violation");
    }

    // ─── G-N4-8 : Gate refuses foreign-license ledger ─────────────────
    [Fact(DisplayName = "G-N4-8 Gate REFUSES ledger bound to a DIFFERENT license ('fidelity-violation')")]
    public void G_N4_8_gate_refuses_foreign_ledger()
    {
        if (!Active) return;
        var licA   = SignedLicense(Lane, 6000);
        var licB   = SignedLicense(Lane, 8000); // same lane, different licence
        licA.LicenseHashBlake2b.Should().NotBe(licB.LicenseHashBlake2b, $"{Ns}|fixture-license-collision");
        var ledForB = EmptyLedger(licB);
        var spend   = SignedSpend(Lane, PlanHashA, 100);
        FluentActions.Invoking(() => NativityBudgetGate.Authorize(licA, ledForB, spend, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.nativity.budget|fidelity-violation");
    }

    // ─── G-N4-9 : Cap boundary (== cap accepted; cap+1 refused) ───────
    [Fact(DisplayName = "G-N4-9 Gate accepts total==cap; REFUSES total>cap ('fidelity-violation')")]
    public void G_N4_9_cap_boundary()
    {
        if (!Active) return;
        const int Cap = 6000;
        var lic = SignedLicense(Lane, Cap);
        var led = EmptyLedger(lic);

        // First spend lands us at exactly cap → accepted.
        var spendExact = SignedSpend(Lane, PlanHashA, Cap);
        var ledFull    = NativityBudgetLedgerSigner.Append(lic, led, spendExact, D, E, N);
        ledFull.TotalSpentBp.Should().Be(Cap);

        // Any further spend → refused (cap exceeded by 1+).
        var spendOver = SignedSpend(Lane, PlanHashB, 1);
        FluentActions.Invoking(() => NativityBudgetGate.Authorize(lic, ledFull, spendOver, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.nativity.budget|fidelity-violation");

        // And: a fresh ledger with a spend > cap is refused immediately.
        var spendTooBig = SignedSpend(Lane, PlanHashC, Cap + 1);
        FluentActions.Invoking(() => NativityBudgetGate.Authorize(lic, led, spendTooBig, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.nativity.budget|fidelity-violation");
    }

    // ─── G-N4-10 : Double-spend refused ───────────────────────────────
    [Fact(DisplayName = "G-N4-10 Gate REFUSES double-spend (same SpendHash twice)")]
    public void G_N4_10_double_spend_refused()
    {
        if (!Active) return;
        var lic   = SignedLicense(Lane, 6000);
        var led0  = EmptyLedger(lic);
        var spend = SignedSpend(Lane, PlanHashA, 100);

        var led1 = NativityBudgetLedgerSigner.Append(lic, led0, spend, D, E, N);
        led1.AcceptedSpendHashesBlake2b.Should().ContainSingle().Which.Should().Be(spend.SpendHashBlake2b);

        FluentActions.Invoking(() => NativityBudgetLedgerSigner.Append(lic, led1, spend, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.nativity.budget|fidelity-violation", $"{Ns}|double-spend-must-refuse");
    }

    // ─── G-N4-11 : Determinism + canonical sort ───────────────────────
    [Fact(DisplayName = "G-N4-11 Append determinism + canonical spend-hash sort independent of insertion order")]
    public void G_N4_11_determinism()
    {
        if (!Active) return;
        var lic = SignedLicense(Lane, 9000);

        var spendA = SignedSpend(Lane, PlanHashA, 100);
        var spendB = SignedSpend(Lane, PlanHashB, 200);

        var ledAB = NativityBudgetLedgerSigner.Append(lic,
                        NativityBudgetLedgerSigner.Append(lic, EmptyLedger(lic), spendA, D, E, N),
                        spendB, D, E, N);
        var ledBA = NativityBudgetLedgerSigner.Append(lic,
                        NativityBudgetLedgerSigner.Append(lic, EmptyLedger(lic), spendB, D, E, N),
                        spendA, D, E, N);

        ledAB.TotalSpentBp.Should().Be(300);
        ledBA.TotalSpentBp.Should().Be(300);
        ledAB.AcceptedSpendHashesBlake2b
            .Should().Equal(ledBA.AcceptedSpendHashesBlake2b, $"{Ns}|spend-hash-list-not-canonical");
        ledAB.LedgerHashBlake2b.Should().Be(ledBA.LedgerHashBlake2b, $"{Ns}|ledger-hash-non-deterministic");
        ledAB.SignatureHex.Should().Be(ledBA.SignatureHex, $"{Ns}|ledger-signature-non-deterministic");
        ledAB.AcceptedSpendHashesBlake2b
            .Should().BeInAscendingOrder(StringComparer.Ordinal, $"{Ns}|spend-hash-list-not-sorted");
    }

    // ─── G-N4-12 : Charter Rule 13 surveillance ───────────────────────
    [Fact(DisplayName = "G-N4-12 Public surfaces contain no pixel/video/frame substrings")]
    public void G_N4_12_charter_rule_13()
    {
        var surfaces = new[]
        {
            typeof(CulturalFidelityLicense),
            typeof(NativityBudgetSpend),
            typeof(NativityBudgetLedger),
        };
        foreach (var t in surfaces)
        {
            foreach (var p in t.GetProperties())
            {
                var name = p.Name.ToLowerInvariant();
                name.Should().NotContain("pixel", $"{Ns}|forbidden-pixel-on-{t.Name}");
                name.Should().NotContain("video", $"{Ns}|forbidden-video-on-{t.Name}");
                name.Should().NotContain("frame", $"{Ns}|forbidden-frame-on-{t.Name}");
            }
        }
    }
}
