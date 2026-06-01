// E42 — Symbolic Motion Language (SML).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

namespace IntegrationTests.Sml;

[Trait("Phase", "Real-Sml-E42")]
public sealed class SmlMotionTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    [Fact]
    public void Signed_Verifies()
    {
        var r = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("shot-01", "emb-hero", ArchetypeKind.Hero), D, E, N);
        SmlMotionSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(SmlMotionReceipt.SchemaTag);
    }

    [Fact]
    public void Hero_Has_Circular_Continuous_Motion()
    {
        var r = SmlMotionSigner.Assemble("shot-01", "emb-hero", ArchetypeKind.Hero);
        r.CircularPathBias.Should().BeGreaterThan(r.AngularPathBias);
        r.RhythmContinuity.Should().BeGreaterThan(r.InterruptionFrequency);
    }

    [Fact]
    public void Villain_Has_Angular_Interrupted_Motion()
    {
        var r = SmlMotionSigner.Assemble("shot-01", "emb-villain", ArchetypeKind.Villain);
        r.AngularPathBias.Should().BeGreaterThan(r.CircularPathBias);
        r.InterruptionFrequency.Should().BeGreaterThan(r.RhythmContinuity);
    }

    [Fact]
    public void Neutral_Is_Symmetric()
    {
        var r = SmlMotionSigner.Assemble("shot-01", "emb-neu", ArchetypeKind.Neutral);
        r.AngularPathBias.Should().Be(r.CircularPathBias);
        r.RhythmContinuity.Should().Be(r.InterruptionFrequency);
    }

    [Fact]
    public void Determinism()
    {
        var a = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("shot-01", "emb-hero", ArchetypeKind.Hero), D, E, N);
        var b = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("shot-01", "emb-hero", ArchetypeKind.Hero), D, E, N);
        a.MotionHashBlake2b.Should().Be(b.MotionHashBlake2b);
    }

    [Fact]
    public void Different_Archetype_Different_Hash()
    {
        var h = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("shot-01", "emb", ArchetypeKind.Hero), D, E, N);
        var v = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("shot-01", "emb", ArchetypeKind.Villain), D, E, N);
        h.MotionHashBlake2b.Should().NotBe(v.MotionHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Shot()
    {
        Action a = () => SmlMotionSigner.Assemble("", "e", ArchetypeKind.Hero);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.sml.motion|shot-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Embodiment()
    {
        Action a = () => SmlMotionSigner.Assemble("s", "", ArchetypeKind.Hero);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.sml.motion|embodiment-id-empty");
    }

    [Fact]
    public void Tamper_Angular_Breaks_Verify()
    {
        var r = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("s", "e", ArchetypeKind.Hero), D, E, N);
        SmlMotionSigner.Verify(r with { AngularPathBias = 0.99 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Archetype_Breaks_Verify()
    {
        var r = SmlMotionSigner.Sign(SmlMotionSigner.Assemble("s", "e", ArchetypeKind.Hero), D, E, N);
        SmlMotionSigner.Verify(r with { Archetype = ArchetypeKind.Villain }, E, N).Should().BeFalse();
    }
}
