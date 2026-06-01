// E19.K3 — Casting pool aggregate.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using SharedLibrary.Intelligence.Cast.V1.Pool;
using Xunit;

namespace IntegrationTests.Cast;

[Trait("Phase", "Real-Cast-K3")]
public sealed class CastingPoolTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CastingCandidate Cand(string id, string m = "morph.divine", string v = "voice.tenor", string t = "temp.serene", long avail = 1_000_000L)
        => CastingCandidateSigner.Sign(CastingCandidateSigner.Assemble(id, m, v, t, avail), D, E, N);

    private static CastingPool Signed() =>
        CastingPoolSigner.Sign(
            CastingPoolSigner.Assemble(ImmutableArray.Create(Cand("c-krishna"), Cand("c-arjuna", "morph.warrior", "voice.bass", "temp.fierce")), E, N),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var p = Signed();
        CastingPoolSigner.Verify(p, E, N).Should().BeTrue();
        p.Schema.Should().Be(CastingPool.SchemaTag);
    }

    [Fact]
    public void Candidates_Are_Sorted_Ordinal()
    {
        var p = Signed();
        p.Candidates[0].CandidateId.Should().Be("c-arjuna");
        p.Candidates[1].CandidateId.Should().Be("c-krishna");
    }

    [Fact]
    public void Refuses_Default()
    {
        Action a = () => CastingPoolSigner.Assemble(default, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.pool|candidates-default");
    }

    [Fact]
    public void Refuses_Empty()
    {
        Action a = () => CastingPoolSigner.Assemble(ImmutableArray<CastingCandidate>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.pool|candidates-empty");
    }

    [Fact]
    public void Refuses_Duplicate_Id()
    {
        Action a = () => CastingPoolSigner.Assemble(ImmutableArray.Create(Cand("c-x"), Cand("c-x", "morph.other")), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.pool|candidate-id-duplicate");
    }

    [Fact]
    public void Refuses_Unsigned_Candidate()
    {
        var bad = CastingCandidateSigner.Assemble("c-bad", "m", "v", "t", 0);
        Action a = () => CastingPoolSigner.Assemble(ImmutableArray.Create(bad), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.pool|candidate-unsigned");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var p = Signed();
        var tampered = p with { Candidates = p.Candidates.RemoveAt(0) };
        CastingPoolSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var p = Signed();
        CastingPoolSigner.Verify(p with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
