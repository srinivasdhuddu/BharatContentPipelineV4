// E8.R3 — Regen chain aggregate.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Regen.V1.Chain;
using SharedLibrary.Intelligence.Regen.V1.Request;
using Xunit;

namespace IntegrationTests.Regen;

[Trait("Phase", "Real-Regen-R3")]
public sealed class RegenChainAggregateTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Axis = "axis.story";
    private const string Genesis = "0000000000000000000000000000000000000000000000000000000000000000";

    private static RegenRequest Req(string id, string axis, string prev, int attempt, long score = 100_000L, long threshold = 500_000L) =>
        RegenRequestSigner.Sign(RegenRequestSigner.Assemble(id, axis, prev, attempt, score, threshold), D, E, N);

    private static ImmutableArray<RegenRequest> Chain3()
    {
        var r1 = Req("r1", Axis, Genesis, 1);
        var r2 = Req("r2", Axis, r1.RequestHashBlake2b, 2);
        var r3 = Req("r3", Axis, r2.RequestHashBlake2b, 3);
        return ImmutableArray.Create(r1, r2, r3);
    }

    [Fact]
    public void Signed_Chain_Verifies()
    {
        var c = RegenChainSigner.Sign(RegenChainSigner.Assemble(Chain3(), E, N), D, E, N);
        RegenChainSigner.Verify(c, E, N).Should().BeTrue();
        c.Schema.Should().Be(RegenChain.SchemaTag);
        c.Axis.Should().Be(Axis);
        c.Requests.Length.Should().Be(3);
    }

    [Fact]
    public void Refuses_Default()
    {
        Action a = () => RegenChainSigner.Assemble(default, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.chain|requests-default");
    }

    [Fact]
    public void Refuses_Empty()
    {
        Action a = () => RegenChainSigner.Assemble(ImmutableArray<RegenRequest>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.chain|requests-empty");
    }

    [Fact]
    public void Refuses_Axis_Mismatch()
    {
        var r1 = Req("r1", Axis, Genesis, 1);
        var r2 = Req("r2", "axis.other", r1.RequestHashBlake2b, 2);
        Action a = () => RegenChainSigner.Assemble(ImmutableArray.Create(r1, r2), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.chain|axis-mismatch");
    }

    [Fact]
    public void Refuses_Attempt_Not_Monotonic()
    {
        var r1 = Req("r1", Axis, Genesis, 1);
        var r3 = Req("r3", Axis, r1.RequestHashBlake2b, 3);
        Action a = () => RegenChainSigner.Assemble(ImmutableArray.Create(r1, r3), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.chain|attempt-not-monotonic");
    }

    [Fact]
    public void Refuses_Chain_Broken()
    {
        var r1 = Req("r1", Axis, Genesis, 1);
        var r2 = Req("r2", Axis, Genesis, 2); // prev should be r1.Hash, not Genesis
        Action a = () => RegenChainSigner.Assemble(ImmutableArray.Create(r1, r2), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.chain|chain-broken");
    }

    [Fact]
    public void Refuses_Unsigned_Request()
    {
        var unsigned = RegenRequestSigner.Assemble("r", Axis, Genesis, 1, 0, 0);
        Action a = () => RegenChainSigner.Assemble(ImmutableArray.Create(unsigned), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.chain|request-unsigned");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var c = RegenChainSigner.Sign(RegenChainSigner.Assemble(Chain3(), E, N), D, E, N);
        RegenChainSigner.Verify(c with { Axis = "axis.tamper" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var c = RegenChainSigner.Sign(RegenChainSigner.Assemble(Chain3(), E, N), D, E, N);
        RegenChainSigner.Verify(c with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
