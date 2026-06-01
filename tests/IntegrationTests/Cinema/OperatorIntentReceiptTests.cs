// Phase B substrate — OperatorIntentReceipt (E48) signer.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-OperatorIntent")]
public sealed class OperatorIntentReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";

    private static CinemaOsRequest SignedRequest(OutputFormat fmt)
    {
        var draft = CinemaOsRequestSigner.Assemble(
            "job_intent", StoryCategory.T2DevotionalReel, NativityLane.N01Telugu,
            fmt, DimensionalStyle.Dim3DFull, 1, FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    [Fact]
    public void Assemble_Sign_Verify_Roundtrip()
    {
        var req = SignedRequest(OutputFormat.F0Slideshow);
        var receipt = OperatorIntentReceiptSigner.Assemble(req.JobId, "op_brother", "elect-slideshow", req, FixedUtcIso);
        var signed = OperatorIntentReceiptSigner.Sign(receipt, D, E, N);

        signed.ElectedFormat.Should().Be(OutputFormat.F0Slideshow);
        signed.ElectedContract.Should().Be(PerformanceContractTag.Slideshow);
        signed.RequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
        OperatorIntentReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Real_Performance_Election_Captured()
    {
        var req = SignedRequest(OutputFormat.F1FullThreeDRuntime);
        var receipt = OperatorIntentReceiptSigner.Assemble(req.JobId, "op_brother", "elect-real-performance", req, FixedUtcIso);
        var signed = OperatorIntentReceiptSigner.Sign(receipt, D, E, N);

        signed.ElectedContract.Should().Be(PerformanceContractTag.RealPerformance);
        OperatorIntentReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Tampered_OperatorId_Breaks_Verify()
    {
        var req = SignedRequest(OutputFormat.F1FullThreeDRuntime);
        var receipt = OperatorIntentReceiptSigner.Assemble(req.JobId, "op_brother", "elect-real-performance", req, FixedUtcIso);
        var signed = OperatorIntentReceiptSigner.Sign(receipt, D, E, N);
        OperatorIntentReceiptSigner.Verify(signed with { OperatorId = "evil" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Refuses_Unsigned_Request()
    {
        var draft = CinemaOsRequestSigner.Assemble(
            "job_intent", StoryCategory.T1NewsShortForm, NativityLane.N02Hindi,
            OutputFormat.F1FullThreeDRuntime, DimensionalStyle.Dim3DFull, 1, FixedUtcIso);
        Action a = () => OperatorIntentReceiptSigner.Assemble(draft.JobId, "op_brother", "elect-real-performance", draft, FixedUtcIso);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.os.intent|request-unsigned");
    }

    [Fact]
    public void Refuses_JobId_Mismatch()
    {
        var req = SignedRequest(OutputFormat.F1FullThreeDRuntime);
        Action a = () => OperatorIntentReceiptSigner.Assemble("other_job", "op_brother", "elect-real-performance", req, FixedUtcIso);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.os.intent|job-id-mismatch");
    }
}
