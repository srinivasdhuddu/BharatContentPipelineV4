// Bharat Cinema OS · Tier 4.10 · PrivacyBudget integration lock gate.
//
// Env: RUN_PRIVACY_BUDGET_V1_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.PrivacyBudget.V1;
using Xunit;

namespace StackDiscipline.PrivacyBudgetV1LockGate;

public sealed class PrivacyBudgetIntegrationV1LockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_PRIVACY_BUDGET_V1_LOCK") == "1";

    private static string Hex64(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static IReadOnlyDictionary<PrivacyAxisId, double> Eps5(double v) =>
        Enum.GetValues<PrivacyAxisId>().ToDictionary(a => a, _ => v);

    private static IReadOnlyDictionary<PrivacyAxisId, double> Zeros5() =>
        Enum.GetValues<PrivacyAxisId>().ToDictionary(a => a, _ => 0.0);

    // ---- ungated pins ----

    [Fact] public void Schema_Pinned()
    {
        PrivacyBudgetRecord.SchemaTag.Should().Be("cinema.privacy.budget.record.v1");
        PrivacyBudgetRecord.AxisCardinality.Should().Be(5);
        PrivacyBudgetRecord.EpsilonMin.Should().Be(0.0);
        PrivacyBudgetRecord.EpsilonMax.Should().Be(100.0);
    }

    [Fact] public void Namespaces_Pinned()
    {
        PrivacyBudgetSigner .Ns.Should().Be("cinema.privacy.budget.record");
        PrivacyBudgetService.Ns.Should().Be("cinema.privacy.budget.service");
    }

    [Fact] public void FiveAxes_Contiguous_From_1()
    {
        Enum.GetValues<PrivacyAxisId>().Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3, 4, 5);
    }

    // ---- env-gated ----

    [Fact] public void Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var r = PrivacyBudgetSigner.Mint("krishna|lane01", Eps5(1.0), Zeros5(), D, E, N);
        PrivacyBudgetSigner.Verify(r, E, N).Should().BeTrue();
    }

    [Fact] public void MissingAxis_OnEpsilon_Rejected()
    {
        if (!Active) return;
        var partial = new Dictionary<PrivacyAxisId, double>
        {
            [PrivacyAxisId.Text] = 1.0, [PrivacyAxisId.Voice] = 1.0,
            [PrivacyAxisId.Face] = 1.0, [PrivacyAxisId.Performance] = 1.0,
        };
        Action act = () => PrivacyBudgetSigner.Mint("s", partial, Zeros5(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*epsilon-axis-count*");
    }

    [Fact] public void Spent_GreaterThan_Epsilon_Rejected_AtMint()
    {
        if (!Active) return;
        var spent = Eps5(2.0); // 2 > 1
        Action act = () => PrivacyBudgetSigner.Mint("s", Eps5(1.0), spent, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*spent-exceeds-epsilon*");
    }

    [Fact] public void Charge_Negative_Rejected()
    {
        if (!Active) return;
        var r = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        Action act = () => PrivacyBudgetService.Charge(r, PrivacyAxisId.Text, -0.1, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*delta-not-finite-or-negative*");
    }

    [Fact] public void Charge_Exceeds_Epsilon_Rejected()
    {
        if (!Active) return;
        var r = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        Action act = () => PrivacyBudgetService.Charge(r, PrivacyAxisId.Text, 1.5, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*charge-exceeds-epsilon*");
    }

    [Fact] public void IsFrozen_True_When_Spent_Equals_Epsilon()
    {
        if (!Active) return;
        var r0 = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        var r1 = PrivacyBudgetService.Charge(r0, PrivacyAxisId.Voice, 1.0, D, E, N);
        PrivacyBudgetService.IsFrozen(r1, PrivacyAxisId.Voice).Should().BeTrue();
        PrivacyBudgetService.IsFrozen(r1, PrivacyAxisId.Text) .Should().BeFalse();
    }

    [Fact] public void Frozen_Axis_Refuses_Further_Charge()
    {
        if (!Active) return;
        var r0 = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        var r1 = PrivacyBudgetService.Charge(r0, PrivacyAxisId.Voice, 1.0, D, E, N);
        Action act = () => PrivacyBudgetService.Charge(r1, PrivacyAxisId.Voice, 0.001, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*axis-frozen*");
    }

    [Fact] public void Charge_IsImmutable_PreviousRecord_Unchanged()
    {
        if (!Active) return;
        var r0 = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        var r1 = PrivacyBudgetService.Charge(r0, PrivacyAxisId.Text, 0.3, D, E, N);
        r0.SpentByAxis[PrivacyAxisId.Text].Should().Be(0.0);  // original intact
        r1.SpentByAxis[PrivacyAxisId.Text].Should().Be(0.3);
        PrivacyBudgetSigner.Verify(r0, E, N).Should().BeTrue();
        PrivacyBudgetSigner.Verify(r1, E, N).Should().BeTrue();
    }

    [Fact] public void CacheKeyExtension_Deterministic_For_Same_Inputs()
    {
        if (!Active) return;
        var r = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        var k1 = PrivacyBudgetService.ComposeCacheKeyExtension(r, 42L, Hex64("w"), Hex64("i"));
        var k2 = PrivacyBudgetService.ComposeCacheKeyExtension(r, 42L, Hex64("w"), Hex64("i"));
        k1.Should().Be(k2);
        k1.Length.Should().Be(64);
    }

    [Fact] public void CacheKeyExtension_Changes_When_AxisFrozen()
    {
        if (!Active) return;
        var r0 = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        var r1 = PrivacyBudgetService.Charge(r0, PrivacyAxisId.Memory, 1.0, D, E, N);
        var k0 = PrivacyBudgetService.ComposeCacheKeyExtension(r0, 7L, Hex64("w"), Hex64("i"));
        var kF = PrivacyBudgetService.ComposeCacheKeyExtension(r1, 7L, Hex64("w"), Hex64("i"));
        k0.Should().NotBe(kF);
    }

    [Fact] public void EpsilonHash_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var r = PrivacyBudgetSigner.Mint("s", Eps5(1.0), Zeros5(), D, E, N);
        var bad = r with { EpsilonHashBlake2bHex = new string('0', 64) };
        PrivacyBudgetSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Nan_Or_Inf_Epsilon_Rejected_AtMint()
    {
        if (!Active) return;
        var eps = Eps5(1.0).ToDictionary(p => p.Key, p => p.Value);
        eps[PrivacyAxisId.Text] = double.NaN;
        Action act = () => PrivacyBudgetSigner.Mint("s", eps, Zeros5(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*not-finite*");
    }

    [Fact] public void Epsilon_OutOfRange_Rejected_AtMint()
    {
        if (!Active) return;
        var eps = Eps5(101.0);
        Action act = () => PrivacyBudgetSigner.Mint("s", eps, Zeros5(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*oor*");
    }
}
