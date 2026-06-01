// E29 — Addictive Creator Surface.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.UxCreator.V1;
using Xunit;

namespace IntegrationTests.UxCreator;

[Trait("Phase", "Real-UxCreator-E29")]
public sealed class CreatorSurfaceTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const long T0 = 1_746_360_000_000_000L;

    private static CreatorTimelineMoment Moment(int i, bool pull = false)
        => CreatorTimelineMomentSigner.Sign(
            CreatorTimelineMomentSigner.Assemble(
                i, T0 + i,
                "DSL-" + i, "TASTE-" + i, "TENSOR-" + i, "SCENE-" + i, pull),
            D, E, N);

    private static ImmutableArray<CreatorTimelineMoment> Three()
        => ImmutableArray.Create(Moment(0), Moment(1, pull: true), Moment(2));

    [Fact]
    public void Timeline_Verifies()
    {
        var t = CreatorSurfaceTimelineSigner.Sign(CreatorSurfaceTimelineSigner.Assemble("sess", "creator", Three()), D, E, N);
        CreatorSurfaceTimelineSigner.Verify(t, E, N).Should().BeTrue();
        t.Moments.Length.Should().Be(3);
        t.Schema.Should().Be(CreatorSurfaceTimeline.SchemaTag);
    }

    [Fact]
    public void Each_Moment_Verifies()
    {
        foreach (var m in Three()) CreatorTimelineMomentSigner.Verify(m, E, N).Should().BeTrue();
    }

    [Fact]
    public void Determinism()
    {
        var a = CreatorSurfaceTimelineSigner.Sign(CreatorSurfaceTimelineSigner.Assemble("s", "c", Three()), D, E, N);
        var b = CreatorSurfaceTimelineSigner.Sign(CreatorSurfaceTimelineSigner.Assemble("s", "c", Three()), D, E, N);
        a.TimelineHashBlake2b.Should().Be(b.TimelineHashBlake2b);
    }

    [Fact]
    public void Pull_To_Regenerate_Surfaces_In_Hash()
    {
        var noPull = Moment(0, pull: false);
        var pull = Moment(0, pull: true);
        noPull.MomentHashBlake2b.Should().NotBe(pull.MomentHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Session_Id()
    {
        Action a = () => CreatorSurfaceTimelineSigner.Assemble("", "c", Three());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.creator.timeline|session-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Creator_Id()
    {
        Action a = () => CreatorSurfaceTimelineSigner.Assemble("s", "", Three());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.creator.timeline|creator-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Moments()
    {
        Action a = () => CreatorSurfaceTimelineSigner.Assemble("s", "c", ImmutableArray<CreatorTimelineMoment>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.creator.timeline|moments-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Moment()
    {
        var b = Three().ToBuilder();
        b[1] = b[1] with { MomentHashBlake2b = "", SignatureHex = "" };
        Action a = () => CreatorSurfaceTimelineSigner.Assemble("s", "c", b.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.creator.timeline|moment-unsigned");
    }

    [Fact]
    public void Refuses_Non_Sequential_Index()
    {
        var b = Three().ToBuilder();
        b[2] = b[2] with { MomentIndex = 99 };
        Action a = () => CreatorSurfaceTimelineSigner.Assemble("s", "c", b.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.creator.timeline|moment-index-non-sequential");
    }

    [Fact]
    public void Moment_Refuses_Negative_Index()
    {
        Action a = () => CreatorTimelineMomentSigner.Assemble(-1, T0, "D", "T", "PT", "SG", false);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.creator.moment|moment-index-negative");
    }

    [Fact]
    public void Moment_Refuses_Empty_Scene_Graph_Hash()
    {
        Action a = () => CreatorTimelineMomentSigner.Assemble(0, T0, "D", "T", "PT", "", false);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.creator.moment|scene-graph-hash-empty");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var t = CreatorSurfaceTimelineSigner.Sign(CreatorSurfaceTimelineSigner.Assemble("s", "c", Three()), D, E, N);
        CreatorSurfaceTimelineSigner.Verify(t with { CreatorId = "alien" }, E, N).Should().BeFalse();
    }
}
