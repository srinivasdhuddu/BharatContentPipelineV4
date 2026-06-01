// E30 — Audience Why-Engine.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.UxWhy.V1;
using Xunit;

namespace IntegrationTests.UxWhy;

[Trait("Phase", "Real-UxWhy-E30")]
public sealed class WhyExplanationTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static WhyExplanation Build()
        => WhyExplanationSigner.Sign(WhyExplanationSigner.Assemble(
            "FRAME-HASH", 1_746_360_000_000_000L, "CANON-CITATION",
            ImmutableArray.Create("cinema.canon", "cinema.taste", "cinema.uto"),
            "Because Karna chose loyalty over kinship."),
            D, E, N);

    [Fact]
    public void Answer_Verifies()
    {
        var w = Build();
        WhyExplanationSigner.Verify(w, E, N).Should().BeTrue();
        w.ReasonTraceNamespaces.Length.Should().Be(3);
        w.Schema.Should().Be(WhyExplanation.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        Build().AnswerHashBlake2b.Should().Be(Build().AnswerHashBlake2b);
    }

    [Fact]
    public void Reason_Trace_Merkle_Order_Sensitive()
    {
        var a = WhyExplanationSigner.Assemble("F", 1L, "C", ImmutableArray.Create("a", "b"), "ans");
        var b = WhyExplanationSigner.Assemble("F", 1L, "C", ImmutableArray.Create("b", "a"), "ans");
        a.ReasonTraceMerkleHashBlake2b.Should().NotBe(b.ReasonTraceMerkleHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Frame_Receipt_Hash()
    {
        Action a = () => WhyExplanationSigner.Assemble("", 1L, "C", ImmutableArray.Create("ns"), "ans");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.why.answer|frame-receipt-hash-empty");
    }

    [Fact]
    public void Refuses_Non_Positive_Frame_At()
    {
        Action a = () => WhyExplanationSigner.Assemble("F", 0L, "C", ImmutableArray.Create("ns"), "ans");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.why.answer|frame-at-non-positive");
    }

    [Fact]
    public void Refuses_Empty_Canon_Citation()
    {
        Action a = () => WhyExplanationSigner.Assemble("F", 1L, "", ImmutableArray.Create("ns"), "ans");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.why.answer|canon-citation-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Reason_Trace_Namespaces()
    {
        Action a = () => WhyExplanationSigner.Assemble("F", 1L, "C", ImmutableArray<string>.Empty, "ans");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.why.answer|reason-trace-namespaces-empty");
    }

    [Fact]
    public void Refuses_Blank_Reason_Trace_Namespace()
    {
        Action a = () => WhyExplanationSigner.Assemble("F", 1L, "C", ImmutableArray.Create("ns", "  "), "ans");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.why.answer|reason-trace-namespace-blank");
    }

    [Fact]
    public void Refuses_Empty_Plain_Language_Answer()
    {
        Action a = () => WhyExplanationSigner.Assemble("F", 1L, "C", ImmutableArray.Create("ns"), "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.why.answer|plain-language-answer-empty");
    }

    [Fact]
    public void Refuses_Default_Reason_Trace_Namespaces()
    {
        Action a = () => WhyExplanationSigner.Assemble("F", 1L, "C", default, "ans");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.why.answer|reason-trace-namespaces-default");
    }

    [Fact]
    public void Tamper_Frame_Hash_Breaks_Verify()
    {
        var w = Build();
        WhyExplanationSigner.Verify(w with { FrameReceiptHashBlake2b = "ALIEN" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Answer_Text_Breaks_Verify()
    {
        var w = Build();
        WhyExplanationSigner.Verify(w with { PlainLanguageAnswer = "different" }, E, N).Should().BeFalse();
    }
}
