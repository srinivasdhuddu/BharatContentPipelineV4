// E21 — Iteration Economy.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Econ.V1;
using Xunit;

namespace IntegrationTests.Econ;

[Trait("Phase", "Real-Econ-E21")]
public sealed class EconReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EconReceipt Build(
        long fc = 5_000_000, long fw = 100_000_000, long fd = 250_000,
        long bc = 10_000_000, long bw = 200_000_000, long bd = 1_000_000,
        long ac = 5_500_000, long aw = 110_000_000, long ad = 260_000)
        => EconReceiptSigner.Assemble("job-1", "tier-c", fc, fw, fd, bc, bw, bd, ac, aw, ad);

    [Fact]
    public void Signed_Verifies()
    {
        var r = EconReceiptSigner.Sign(Build(), D, E, N);
        EconReceiptSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(EconReceipt.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        var a = EconReceiptSigner.Sign(Build(), D, E, N);
        var b = EconReceiptSigner.Sign(Build(), D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
    }

    [Fact]
    public void Allowed_When_All_Forecasts_Under_Budget()
    {
        var r = Build();
        r.BudgetPassed.Should().BeTrue();
        r.ReasonCode.Should().Be(EconReceipt.ReasonAllowed);
    }

    [Fact]
    public void Blocked_When_Compute_Over_Budget()
    {
        var r = Build(fc: 20_000_000);
        r.BudgetPassed.Should().BeFalse();
        r.ReasonCode.Should().Be(EconReceipt.ReasonBlockedCompute);
    }

    [Fact]
    public void Blocked_When_Watts_Over_Budget()
    {
        var r = Build(fw: 999_000_000);
        r.BudgetPassed.Should().BeFalse();
        r.ReasonCode.Should().Be(EconReceipt.ReasonBlockedWatts);
    }

    [Fact]
    public void Blocked_When_Dollar_Over_Budget()
    {
        var r = Build(fd: 9_999_999);
        r.BudgetPassed.Should().BeFalse();
        r.ReasonCode.Should().Be(EconReceipt.ReasonBlockedDollar);
    }

    [Fact]
    public void Deltas_Are_Actual_Minus_Forecast()
    {
        var r = Build();
        r.DeltaComputeMinutesMicro.Should().Be(r.ActualComputeMinutesMicro - r.ForecastComputeMinutesMicro);
        r.DeltaWattsMicro.Should().Be(r.ActualWattsMicro - r.ForecastWattsMicro);
        r.DeltaDollarMicro.Should().Be(r.ActualDollarMicro - r.ForecastDollarMicro);
    }

    [Fact]
    public void Negative_Delta_When_Actual_Under_Forecast()
    {
        var r = Build(ac: 1_000_000);
        r.DeltaComputeMinutesMicro.Should().BeLessThan(0);
    }

    [Fact]
    public void Refuses_Empty_Job_Id()
    {
        Action a = () => EconReceiptSigner.Assemble("", "k", 1, 1, 1, 2, 2, 2, 1, 1, 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.econ.receipt|job-id-empty");
    }

    [Fact]
    public void Refuses_Negative_Forecast()
    {
        Action a = () => EconReceiptSigner.Assemble("j", "k", -1, 1, 1, 2, 2, 2, 1, 1, 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.econ.receipt|forecast-compute-negative");
    }

    [Fact]
    public void Refuses_Non_Positive_Budget()
    {
        Action a = () => EconReceiptSigner.Assemble("j", "k", 1, 1, 1, 0, 2, 2, 1, 1, 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.econ.receipt|budget-compute-non-positive");
    }

    [Fact]
    public void Tamper_Forecast_Breaks_Verify()
    {
        var r = EconReceiptSigner.Sign(Build(), D, E, N);
        EconReceiptSigner.Verify(r with { ForecastDollarMicro = 1 }, E, N).Should().BeFalse();
    }
}
