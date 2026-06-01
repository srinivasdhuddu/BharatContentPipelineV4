// E16.D1 — Story node primitive (KAN-274).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StoryDiscover.V1.Node;
using Xunit;

namespace IntegrationTests.StoryDiscover;

[Trait("Phase", "Real-StoryDiscover-D1")]
public sealed class StoryNodeTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static StoryNode Signed() =>
        StoryNodeSigner.Sign(StoryNodeSigner.Assemble("n1", "e0", "act.open", 500_000L), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var n = Signed();
        StoryNodeSigner.Verify(n, E, N).Should().BeTrue();
        n.Schema.Should().Be(StoryNode.SchemaTag);
        n.NodeId.Should().Be("n1");
    }

    [Fact]
    public void Refuses_Node_Id_Empty()
    {
        Action a = () => StoryNodeSigner.Assemble("", "e", "act", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.node|node-id-empty");
    }

    [Fact]
    public void Refuses_Entity_Ref_Empty()
    {
        Action a = () => StoryNodeSigner.Assemble("n", "", "act", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.node|entity-ref-empty");
    }

    [Fact]
    public void Refuses_Act_Tag_Empty()
    {
        Action a = () => StoryNodeSigner.Assemble("n", "e", "", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.node|act-tag-empty");
    }

    [Fact]
    public void Different_Mood_Different_Hash()
    {
        var a = StoryNodeSigner.Sign(StoryNodeSigner.Assemble("n", "e", "act", 100_000L), D, E, N);
        var b = StoryNodeSigner.Sign(StoryNodeSigner.Assemble("n", "e", "act", 200_000L), D, E, N);
        a.NodeHashBlake2b.Should().NotBe(b.NodeHashBlake2b);
    }

    [Fact]
    public void Different_Node_Id_Different_Hash()
    {
        var a = StoryNodeSigner.Sign(StoryNodeSigner.Assemble("n1", "e", "act", 0), D, E, N);
        var b = StoryNodeSigner.Sign(StoryNodeSigner.Assemble("n2", "e", "act", 0), D, E, N);
        a.NodeHashBlake2b.Should().NotBe(b.NodeHashBlake2b);
    }

    [Fact]
    public void Tamper_Mood_Breaks_Verify()
    {
        var n = Signed();
        StoryNodeSigner.Verify(n with { MoodMicro = n.MoodMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var n = Signed();
        StoryNodeSigner.Verify(n with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Two_Signs_Same_Hash()
    {
        var a = Signed();
        var b = Signed();
        a.NodeHashBlake2b.Should().Be(b.NodeHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }
}
