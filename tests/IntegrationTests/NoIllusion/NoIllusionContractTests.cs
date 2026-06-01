// E33 — No-Illusion Performance Contract.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.NoIllusion.V1;
using Xunit;

namespace IntegrationTests.NoIllusion;

[Trait("Phase", "Real-NoIllusion-E33")]
public sealed class NoIllusionContractTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static NoIllusionContractReceipt SignedReal() =>
        NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(
                PerformanceContractTag.RealPerformance,
                characterMotionKind: "rigged-skeletal",
                lipsyncKind: "audio-driven-viseme",
                environmentMotionKind: "procedural-emergent",
                bgmKind: NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
                vfxKind: NoIllusionContractReceipt.VfxKindRuntimeEmergent),
            D, E, N);

    private static NoIllusionContractReceipt SignedSlideshow() =>
        NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(PerformanceContractTag.Slideshow, "", "", "", "", ""),
            D, E, N);

    [Fact]
    public void Signed_Real_Verifies_And_Passes()
    {
        var r = SignedReal();
        NoIllusionContractSigner.Verify(r, E, N).Should().BeTrue();
        NoIllusionContractSigner.IsContractPass(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(NoIllusionContractReceipt.SchemaTag);
    }

    [Fact]
    public void Signed_Slideshow_Verifies_And_Passes()
    {
        var r = SignedSlideshow();
        NoIllusionContractSigner.Verify(r, E, N).Should().BeTrue();
        NoIllusionContractSigner.IsContractPass(r, E, N).Should().BeTrue();
        r.ContractTag.Should().Be(PerformanceContractTag.Slideshow);
    }

    [Theory]
    [InlineData("", "audio-driven-viseme", "procedural-emergent", "character-motion-kind-empty")]
    [InlineData("rigged-skeletal", "", "procedural-emergent", "lipsync-kind-empty")]
    [InlineData("rigged-skeletal", "audio-driven-viseme", "", "environment-motion-kind-empty")]
    public void Refuses_Empty_Kind(string character, string lipsync, string envMotion, string expectedDetail)
    {
        Action a = () => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance, character, lipsync, envMotion,
            NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
            NoIllusionContractReceipt.VfxKindRuntimeEmergent);
        a.Should().Throw<InvalidOperationException>().WithMessage($"cinema.contract.noillusion|{expectedDetail}");
    }

    [Theory]
    [InlineData("static", "character-motion-kind-illusion-forbidden")]
    [InlineData("talking-head", "character-motion-kind-illusion-forbidden")]
    [InlineData("stock", "character-motion-kind-illusion-forbidden")]
    public void Refuses_Illusion_Kind(string forbidden, string expectedDetail)
    {
        Action a = () => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance, forbidden, "audio-driven-viseme", "procedural-emergent",
            NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
            NoIllusionContractReceipt.VfxKindRuntimeEmergent);
        a.Should().Throw<InvalidOperationException>().WithMessage($"cinema.contract.noillusion|{expectedDetail}");
    }

    [Fact]
    public void Refuses_Bgm_Not_AdaptiveOrchestrated()
    {
        Action a = () => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance, "rigged-skeletal", "audio-driven-viseme", "procedural-emergent",
            "background-loop", NoIllusionContractReceipt.VfxKindRuntimeEmergent);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.contract.noillusion|bgm-kind-not-adaptive-orchestrated");
    }

    [Fact]
    public void Refuses_Vfx_Not_RuntimeEmergent()
    {
        Action a = () => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance, "rigged-skeletal", "audio-driven-viseme", "procedural-emergent",
            NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated, "after-effects-comp");
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.contract.noillusion|vfx-kind-not-runtime-emergent");
    }

    [Fact]
    public void Tamper_Kind_Breaks_Verify()
    {
        var r = SignedReal();
        var bad = r with { CharacterMotionKind = "static" };
        NoIllusionContractSigner.Verify(bad, E, N).Should().BeFalse();
        NoIllusionContractSigner.IsContractPass(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var r = SignedReal();
        NoIllusionContractSigner.Verify(r with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void IsContractPass_Rejects_Unsigned_Even_If_Kinds_Valid()
    {
        var draft = NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance, "rigged-skeletal", "audio-driven-viseme", "procedural-emergent",
            NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
            NoIllusionContractReceipt.VfxKindRuntimeEmergent);
        NoIllusionContractSigner.IsContractPass(draft, E, N).Should().BeFalse();
    }

    [Fact]
    public void Deterministic_Sign_Across_Calls()
    {
        var a = SignedReal();
        var b = SignedReal();
        a.ContractHashBlake2b.Should().Be(b.ContractHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }
}
