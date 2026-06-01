// E48 — OperatorIntent (engine admission gate).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Intent.V1;
using IntegrationTests.Fixtures;
using Xunit;

namespace IntegrationTests.Intent;

[Trait("Phase", "Real-Intent-E48")]
public sealed class OperatorIntentTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static OperatorIntentReceipt SignedReal() =>
        OperatorIntentSigner.Sign(
            OperatorIntentSigner.Assemble(
                intentId: "intent-001",
                operatorId: "op-brother",
                storyAxisTag: "founders-arc",
                nativityAxisTag: "bharat-classical",
                performanceMode: PerformanceModeTag.RealPerformance,
                targetEmbodimentId: "emb-hero",
                targetDurationSeconds: 30,
                targetFramesPerSecond: 24,
                createdAtUtc: IntentTestFixtures.FixedUtc),
            D, E, N);

    private static OperatorIntentReceipt SignedSlideshow() =>
        OperatorIntentSigner.Sign(
            OperatorIntentSigner.Assemble(
                intentId: "intent-slideshow",
                operatorId: "op-brother",
                storyAxisTag: "founders-arc",
                nativityAxisTag: "bharat-classical",
                performanceMode: PerformanceModeTag.Slideshow,
                targetEmbodimentId: "emb-slides",
                targetDurationSeconds: 15,
                targetFramesPerSecond: 24,
                createdAtUtc: IntentTestFixtures.FixedUtc),
            D, E, N);

    [Fact]
    public void Signed_Real_Verifies_And_Admits()
    {
        var r = SignedReal();
        OperatorIntentSigner.Verify(r, E, N).Should().BeTrue();
        OperatorIntentAdmission.Admit(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(OperatorIntentReceipt.SchemaTag);
    }

    [Fact]
    public void Signed_Slideshow_Verifies_And_Admits()
    {
        var r = SignedSlideshow();
        OperatorIntentAdmission.Admit(r, E, N).Should().BeTrue();
        r.PerformanceMode.Should().Be(PerformanceModeTag.Slideshow);
    }

    [Fact]
    public void Admit_Null_False()
    {
        OperatorIntentAdmission.Admit(null, E, N).Should().BeFalse();
    }

    [Fact]
    public void Admit_Unsigned_False()
    {
        var draft = OperatorIntentSigner.Assemble(
            "i", "o", "s", "n", PerformanceModeTag.RealPerformance, "emb", 10, 24,
            IntentTestFixtures.FixedUtc);
        OperatorIntentAdmission.Admit(draft, E, N).Should().BeFalse();
    }

    [Fact]
    public void Admit_Wrong_Schema_False()
    {
        var r = SignedReal() with { Schema = "cinema.intent.operator.v2" };
        OperatorIntentAdmission.Admit(r, E, N).Should().BeFalse();
    }

    [Theory]
    [InlineData("", "o", "s", "n", "emb", "intent-id-empty")]
    [InlineData("i", "", "s", "n", "emb", "operator-id-empty")]
    [InlineData("i", "o", "", "n", "emb", "story-axis-empty")]
    [InlineData("i", "o", "s", "", "emb", "nativity-axis-empty")]
    [InlineData("i", "o", "s", "n", "", "target-embodiment-empty")]
    public void Refuses_Empty_Fields(string intent, string op, string story, string nativity, string emb, string expected)
    {
        Action a = () => OperatorIntentSigner.Assemble(
            intent, op, story, nativity, PerformanceModeTag.RealPerformance, emb, 10, 24,
            IntentTestFixtures.FixedUtc);
        a.Should().Throw<InvalidOperationException>().WithMessage($"cinema.intent.operator|{expected}");
    }

    [Fact]
    public void Refuses_NonPositive_Duration()
    {
        Action a = () => OperatorIntentSigner.Assemble(
            "i", "o", "s", "n", PerformanceModeTag.RealPerformance, "emb", 0, 24,
            IntentTestFixtures.FixedUtc);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.intent.operator|target-duration-non-positive");
    }

    [Fact]
    public void Refuses_NonPositive_Fps()
    {
        Action a = () => OperatorIntentSigner.Assemble(
            "i", "o", "s", "n", PerformanceModeTag.RealPerformance, "emb", 10, 0,
            IntentTestFixtures.FixedUtc);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.intent.operator|target-fps-non-positive");
    }

    [Fact]
    public void Refuses_NonUtc_Timestamp()
    {
        Action a = () => OperatorIntentSigner.Assemble(
            "i", "o", "s", "n", PerformanceModeTag.RealPerformance, "emb", 10, 24,
            "2026-05-04T12:00:00+05:30");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.intent.operator|created-at-not-utc");
    }

    [Fact]
    public void Tamper_OperatorId_Breaks_Verify()
    {
        var r = SignedReal();
        var bad = r with { OperatorId = "op-impostor" };
        OperatorIntentSigner.Verify(bad, E, N).Should().BeFalse();
        OperatorIntentAdmission.Admit(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_PerformanceMode_Breaks_Verify()
    {
        var r = SignedReal();
        var bad = r with { PerformanceMode = PerformanceModeTag.Slideshow };
        OperatorIntentSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Deterministic_Sign_Across_Calls()
    {
        var a = SignedReal();
        var b = SignedReal();
        a.IntentHashBlake2b.Should().Be(b.IntentHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }
}
