// E50 — ACS + Disc + CPBR trio.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.E50.V1;
using Xunit;

namespace IntegrationTests.E50;

[Trait("Phase", "Real-E50-E50")]
public sealed class E50TrioTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const int Beat = 12;

    private static AcsResonanceScore Acs() => AcsResonanceScoreSigner.Sign(
        AcsResonanceScoreSigner.Assemble(Beat, 850, "MOOD-TENSOR"), D, E, N);

    private static DiscoveryNovelty Disc() => DiscoveryNoveltySigner.Sign(
        DiscoveryNoveltySigner.Assemble("silence-after-vow-then-vyasa-cut", "GRAMMAR-HASH", 920), D, E, N);

    private static CpbrPhysicsBend Cpbr() => CpbrPhysicsBendSigner.Sign(
        CpbrPhysicsBendSigner.Assemble(Beat, CpbrEmotionAxis.Sadness, CpbrBendKind.Gravity, 700), D, E, N);

    private static E50TrioAttestation Build()
        => E50TrioAttestationSigner.Sign(
            E50TrioAttestationSigner.Assemble(Beat, Acs(), Disc(), Cpbr(), E, N), D, E, N);

    [Fact]
    public void Trio_Verifies()
    {
        var t = Build();
        E50TrioAttestationSigner.Verify(t, E, N).Should().BeTrue();
        AcsResonanceScoreSigner.Verify(t.Acs, E, N).Should().BeTrue();
        DiscoveryNoveltySigner.Verify(t.Disc, E, N).Should().BeTrue();
        CpbrPhysicsBendSigner.Verify(t.Cpbr, E, N).Should().BeTrue();
        t.Schema.Should().Be(E50TrioAttestation.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        Build().AttestationHashBlake2b.Should().Be(Build().AttestationHashBlake2b);
    }

    [Fact]
    public void Acs_Refuses_Score_Out_Of_Range()
    {
        Action a = () => AcsResonanceScoreSigner.Assemble(0, 1500, "M");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.acs.resonance|score-out-of-range");
    }

    [Fact]
    public void Acs_Refuses_Empty_Mood_Tensor()
    {
        Action a = () => AcsResonanceScoreSigner.Assemble(0, 500, "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.acs.resonance|mood-tensor-hash-empty");
    }

    [Fact]
    public void Disc_Refuses_Empty_Novelty_Tag()
    {
        Action a = () => DiscoveryNoveltySigner.Assemble("", "G", 500);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.disc.novelty|novelty-tag-empty");
    }

    [Fact]
    public void Disc_Refuses_Rarity_Out_Of_Range()
    {
        Action a = () => DiscoveryNoveltySigner.Assemble("nt", "G", -1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.disc.novelty|rarity-out-of-range");
    }

    [Fact]
    public void Cpbr_Refuses_Non_Canonical_Emotion_Bend_Mapping()
    {
        Action a = () => CpbrPhysicsBendSigner.Assemble(0, CpbrEmotionAxis.Sadness, CpbrBendKind.Wind, 500);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cpbr.physics|emotion-bend-mapping-non-canonical");
    }

    [Fact]
    public void Cpbr_Hope_Wind_Allowed()
    {
        var c = CpbrPhysicsBendSigner.Sign(
            CpbrPhysicsBendSigner.Assemble(0, CpbrEmotionAxis.Hope, CpbrBendKind.Wind, 600), D, E, N);
        CpbrPhysicsBendSigner.Verify(c, E, N).Should().BeTrue();
    }

    [Fact]
    public void Cpbr_Fear_Depth_Allowed()
    {
        var c = CpbrPhysicsBendSigner.Sign(
            CpbrPhysicsBendSigner.Assemble(0, CpbrEmotionAxis.Fear, CpbrBendKind.Depth, 400), D, E, N);
        CpbrPhysicsBendSigner.Verify(c, E, N).Should().BeTrue();
    }

    [Fact]
    public void Trio_Refuses_Acs_Beat_Index_Mismatch()
    {
        var acsOther = AcsResonanceScoreSigner.Sign(
            AcsResonanceScoreSigner.Assemble(Beat + 1, 800, "M"), D, E, N);
        Action a = () => E50TrioAttestationSigner.Assemble(Beat, acsOther, Disc(), Cpbr(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.e50.trio|acs-beat-index-mismatch");
    }

    [Fact]
    public void Trio_Refuses_Cpbr_Beat_Index_Mismatch()
    {
        var cpbrOther = CpbrPhysicsBendSigner.Sign(
            CpbrPhysicsBendSigner.Assemble(Beat + 5, CpbrEmotionAxis.Sadness, CpbrBendKind.Gravity, 700), D, E, N);
        Action a = () => E50TrioAttestationSigner.Assemble(Beat, Acs(), Disc(), cpbrOther, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.e50.trio|cpbr-beat-index-mismatch");
    }

    [Fact]
    public void Tamper_Acs_Inside_Trio_Breaks_Verify()
    {
        var t = Build();
        var tamperedAcs = t.Acs with { ResonanceScoreThousandths = 1 };
        E50TrioAttestationSigner.Verify(t with { Acs = tamperedAcs }, E, N).Should().BeFalse();
    }
}
