// E17.C2 — Canon link primitive (KAN-281).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Canon.V1.Link;
using Xunit;

namespace IntegrationTests.Canon;

[Trait("Phase", "Real-Canon-C2")]
public sealed class CanonLinkTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CanonLink Signed() =>
        CanonLinkSigner.Sign(CanonLinkSigner.Assemble("a", "b", "echoes", 100), D, E, N);

    [Fact] public void Schema_Locked() => Signed().Schema.Should().Be("cinema.canon.link.v1");
    [Fact] public void Signed_Verifies() => CanonLinkSigner.Verify(Signed(), E, N).Should().BeTrue();

    [Fact] public void Refuses_From_Empty()
    {
        Action a = () => CanonLinkSigner.Assemble("", "b", "r", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.link|from-empty");
    }

    [Fact] public void Refuses_To_Empty()
    {
        Action a = () => CanonLinkSigner.Assemble("a", "", "r", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.link|to-empty");
    }

    [Fact] public void Refuses_Relation_Empty()
    {
        Action a = () => CanonLinkSigner.Assemble("a", "b", "", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.link|relation-empty");
    }

    [Fact] public void Refuses_Self_Link()
    {
        Action a = () => CanonLinkSigner.Assemble("a", "a", "r", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.link|self-link");
    }

    [Fact] public void Refuses_Affinity_Negative()
    {
        Action a = () => CanonLinkSigner.Assemble("a", "b", "r", -1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.link|affinity-negative");
    }

    [Fact] public void Tamper_Affinity_Breaks_Verify()
    {
        var l = Signed();
        CanonLinkSigner.Verify(l with { AffinityMicro = l.AffinityMicro + 1 }, E, N).Should().BeFalse();
    }
}
