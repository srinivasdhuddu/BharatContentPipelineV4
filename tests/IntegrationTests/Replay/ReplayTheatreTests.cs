// E24 — Replay Theatre.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Replay.V1;
using Xunit;

namespace IntegrationTests.Replay;

[Trait("Phase", "Real-Replay-E24")]
public sealed class ReplayTheatreTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ReplayRequestReceipt Req(string outHash = "OUT-ORIGINAL")
        => ReplayRequestSigner.Sign(
            ReplayRequestSigner.Assemble("job-1", "REC-ORIG", outHash, 1714838400000000L),
            D, E, N);

    [Fact]
    public void Request_Verifies()
    {
        var r = Req();
        ReplayRequestSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(ReplayRequestReceipt.SchemaTag);
    }

    [Fact]
    public void Determinism_Request()
    {
        var a = Req(); var b = Req();
        a.RequestHashBlake2b.Should().Be(b.RequestHashBlake2b);
    }

    [Fact]
    public void Byte_Equivalent_Reproduction_Passes()
    {
        var req = Req();
        var res = ReplayResultSigner.Sign(ReplayResultSigner.Assemble(req, "OUT-ORIGINAL"), D, E, N);
        res.ByteEquivalent.Should().BeTrue();
        res.Verdict.Should().Be(ReplayVerdict.Pass);
        ReplayResultSigner.Verify(res, E, N).Should().BeTrue();
    }

    [Fact]
    public void Differential_Reproduction_Fails()
    {
        var req = Req();
        var res = ReplayResultSigner.Sign(ReplayResultSigner.Assemble(req, "OUT-DIVERGED"), D, E, N);
        res.ByteEquivalent.Should().BeFalse();
        res.Verdict.Should().Be(ReplayVerdict.Fail);
        ReplayResultSigner.Verify(res, E, N).Should().BeTrue();
    }

    [Fact]
    public void Result_Carries_Request_Link()
    {
        var req = Req();
        var res = ReplayResultSigner.Sign(ReplayResultSigner.Assemble(req, "OUT-ORIGINAL"), D, E, N);
        res.RequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
        res.JobId.Should().Be(req.JobId);
    }

    [Fact]
    public void Refuses_Empty_Job_Id()
    {
        Action a = () => ReplayRequestSigner.Assemble("", "REC", "OUT", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.replay.request|job-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Receipt_Hash()
    {
        Action a = () => ReplayRequestSigner.Assemble("job", "", "OUT", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.replay.request|original-receipt-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Output_Hash()
    {
        Action a = () => ReplayRequestSigner.Assemble("job", "REC", "", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.replay.request|original-output-hash-empty");
    }

    [Fact]
    public void Refuses_Non_Positive_Requested_At()
    {
        Action a = () => ReplayRequestSigner.Assemble("job", "REC", "OUT", 0L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.replay.request|requested-at-non-positive");
    }

    [Fact]
    public void Refuses_Unsigned_Request()
    {
        var unsigned = ReplayRequestSigner.Assemble("job", "REC", "OUT", 1L);
        Action a = () => ReplayResultSigner.Assemble(unsigned, "REPRO");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.replay.result|request-unsigned");
    }

    [Fact]
    public void Refuses_Empty_Reproduced_Hash()
    {
        var req = Req();
        Action a = () => ReplayResultSigner.Assemble(req, "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.replay.result|reproduced-output-hash-empty");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var req = Req();
        var tampered = req with { OriginalOutputHashBlake2b = "TAMPER" };
        ReplayRequestSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
