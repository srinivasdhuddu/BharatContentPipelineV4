// E40 — Performance Language Engine (PLE).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ple.V1;
using Xunit;

namespace IntegrationTests.Ple;

[Trait("Phase", "Real-Ple-E40")]
public sealed class PleGrammarTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static readonly string[] SeventeenLanes = new[]
    {
        "bharat-classical", "bharat-folk", "bharat-tamil-cinema", "bharat-malayalam-cinema",
        "bharat-telugu-cinema", "bharat-kannada-cinema", "bharat-marathi-cinema", "bharat-bengali-cinema",
        "bharat-gujarati-cinema", "bharat-punjabi-cinema", "bharat-bhojpuri-cinema", "bharat-odia-cinema",
        "bharat-assamese-cinema", "bharat-kashmiri-cinema", "bharat-konkani-cinema", "bharat-rajasthani-cinema",
        "bharat-sanskrit-vedic",
    };

    [Fact]
    public void Sampled_And_Signed_Verifies()
    {
        var p = PleGrammarSigner.Sign(PleGrammarSigner.Sample("bharat-classical"), D, E, N);
        PleGrammarSigner.Verify(p, E, N).Should().BeTrue();
        p.Schema.Should().Be(PleGrammarPacket.SchemaTag);
    }

    [Fact]
    public void All_Axes_Within_Unit_Interval()
    {
        var p = PleGrammarSigner.Sample("bharat-classical");
        new[] { p.GestureRhythm, p.EyeContactNorm, p.SilenceBehaviour, p.DevotionalIntensity, p.CinematicTiming }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Determinism_Per_Lane()
    {
        var a = PleGrammarSigner.Sign(PleGrammarSigner.Sample("bharat-folk"), D, E, N);
        var b = PleGrammarSigner.Sign(PleGrammarSigner.Sample("bharat-folk"), D, E, N);
        a.PacketHashBlake2b.Should().Be(b.PacketHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Distinct_Lane_Distinct_Packet()
    {
        var a = PleGrammarSigner.Sample("bharat-classical");
        var b = PleGrammarSigner.Sample("bharat-folk");
        (a.GestureRhythm + a.EyeContactNorm + a.SilenceBehaviour + a.DevotionalIntensity + a.CinematicTiming)
            .Should().NotBe(b.GestureRhythm + b.EyeContactNorm + b.SilenceBehaviour + b.DevotionalIntensity + b.CinematicTiming);
    }

    [Fact]
    public void Seventeen_Lanes_All_Distinct_And_Signable()
    {
        SeventeenLanes.Should().HaveCount(17);
        var hashes = SeventeenLanes
            .Select(l => PleGrammarSigner.Sign(PleGrammarSigner.Sample(l), D, E, N).PacketHashBlake2b)
            .ToArray();
        hashes.Distinct().Should().HaveCount(17);
    }

    [Fact]
    public void Refuses_Empty_Lane()
    {
        Action a = () => PleGrammarSigner.Sample("");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ple.grammar|nativity-axis-empty");
    }

    [Fact]
    public void Assemble_Refuses_Out_Of_Range()
    {
        Action a = () => PleGrammarSigner.Assemble("bharat-classical", 1.2, 0.5, 0.5, 0.5, 0.5);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ple.grammar|gesture-rhythm-out-of-range");
    }

    [Fact]
    public void Assemble_Refuses_NaN()
    {
        Action a = () => PleGrammarSigner.Assemble("bharat-classical", 0.5, double.NaN, 0.5, 0.5, 0.5);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ple.grammar|eye-contact-norm-non-finite");
    }

    [Fact]
    public void Tamper_DevotionalIntensity_Breaks_Verify()
    {
        var p = PleGrammarSigner.Sign(PleGrammarSigner.Sample("bharat-classical"), D, E, N);
        PleGrammarSigner.Verify(p with { DevotionalIntensity = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Manual_Assemble_And_Sign_Verifies()
    {
        var p = PleGrammarSigner.Sign(
            PleGrammarSigner.Assemble("bharat-classical", 0.5, 0.5, 0.5, 0.5, 0.5),
            D, E, N);
        PleGrammarSigner.Verify(p, E, N).Should().BeTrue();
    }
}
