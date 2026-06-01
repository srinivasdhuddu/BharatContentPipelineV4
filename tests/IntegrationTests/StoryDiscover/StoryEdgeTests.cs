// E16.D2 — Story edge primitive (KAN-275).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using Xunit;

namespace IntegrationTests.StoryDiscover;

[Trait("Phase", "Real-StoryDiscover-D2")]
public sealed class StoryEdgeTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static StoryEdge Signed() =>
        StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("n1", "n2", "follows", 100_000L), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var e = Signed();
        StoryEdgeSigner.Verify(e, E, N).Should().BeTrue();
        e.Schema.Should().Be(StoryEdge.SchemaTag);
    }

    [Fact]
    public void Refuses_From_Empty()
    {
        Action a = () => StoryEdgeSigner.Assemble("", "n", "k", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.edge|from-empty");
    }

    [Fact]
    public void Refuses_To_Empty()
    {
        Action a = () => StoryEdgeSigner.Assemble("n", "", "k", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.edge|to-empty");
    }

    [Fact]
    public void Refuses_Kind_Empty()
    {
        Action a = () => StoryEdgeSigner.Assemble("n1", "n2", "", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.edge|kind-empty");
    }

    [Fact]
    public void Refuses_Self_Loop()
    {
        Action a = () => StoryEdgeSigner.Assemble("n1", "n1", "k", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.edge|self-loop");
    }

    [Fact]
    public void Refuses_Weight_Negative()
    {
        Action a = () => StoryEdgeSigner.Assemble("n1", "n2", "k", -1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.edge|weight-negative");
    }

    [Fact]
    public void Different_Weight_Different_Hash()
    {
        var a = StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("n1", "n2", "k", 100), D, E, N);
        var b = StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("n1", "n2", "k", 101), D, E, N);
        a.EdgeHashBlake2b.Should().NotBe(b.EdgeHashBlake2b);
    }

    [Fact]
    public void Tamper_Weight_Breaks_Verify()
    {
        var e = Signed();
        StoryEdgeSigner.Verify(e with { WeightMicro = e.WeightMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        StoryEdgeSigner.Verify(Signed() with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
