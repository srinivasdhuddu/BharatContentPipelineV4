// E17.C1 — Canon entry primitive (KAN-280).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Canon.V1.Entry;
using Xunit;

namespace IntegrationTests.Canon;

[Trait("Phase", "Real-Canon-C1")]
public sealed class CanonEntryTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CanonEntry Signed() =>
        CanonEntrySigner.Sign(CanonEntrySigner.Assemble("nataraj", "bharat", "archetype.dancer", 250_000), D, E, N);

    [Fact]
    public void Schema_Tag_Locked()
    {
        Signed().Schema.Should().Be("cinema.canon.entry.v1");
    }

    [Fact]
    public void Signed_Verifies()
    {
        CanonEntrySigner.Verify(Signed(), E, N).Should().BeTrue();
    }

    [Fact]
    public void Refuses_Entry_Id_Empty()
    {
        Action a = () => CanonEntrySigner.Assemble("", "bharat", "a", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.entry|entry-id-empty");
    }

    [Fact]
    public void Refuses_Tradition_Empty()
    {
        Action a = () => CanonEntrySigner.Assemble("e", "", "a", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.entry|tradition-empty");
    }

    [Fact]
    public void Refuses_Archetype_Tag_Empty()
    {
        Action a = () => CanonEntrySigner.Assemble("e", "t", "", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.entry|archetype-tag-empty");
    }

    [Fact]
    public void Tamper_Tone_Breaks_Verify()
    {
        var e = Signed();
        CanonEntrySigner.Verify(e with { ToneMicro = e.ToneMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Two_Signs_Match()
    {
        var a = Signed();
        var b = Signed();
        a.EntryHashBlake2b.Should().Be(b.EntryHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Unsigned_Fails_Verify()
    {
        var e = CanonEntrySigner.Assemble("e", "t", "a", 0);
        CanonEntrySigner.Verify(e, E, N).Should().BeFalse();
    }
}
