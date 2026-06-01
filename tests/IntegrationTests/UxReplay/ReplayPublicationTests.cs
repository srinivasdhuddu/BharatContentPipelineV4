// E31 — Replay Theatre Public Surface.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.UxReplay.V1;
using Xunit;

namespace IntegrationTests.UxReplay;

[Trait("Phase", "Real-UxReplay-E31")]
public sealed class ReplayPublicationTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Url = "https://replay.bharatcontent.example/karna/2026-05-04";

    private static ReplayPublication Build(string original = "OUTPUT-HASH", string reproduced = "OUTPUT-HASH")
        => ReplayPublicationSigner.Sign(
            ReplayPublicationSigner.Assemble(Url, "RECEIPT-HASH", original, reproduced, 1_746_360_000_000_000L),
            D, E, N);

    [Fact]
    public void Pass_Publication_Verifies()
    {
        var p = Build();
        ReplayPublicationSigner.Verify(p, E, N).Should().BeTrue();
        p.ReproductionPasses.Should().BeTrue();
        p.Schema.Should().Be(ReplayPublication.SchemaTag);
    }

    [Fact]
    public void Fail_Publication_Records_False_Then_Verifies()
    {
        var p = Build(original: "AAA", reproduced: "BBB");
        ReplayPublicationSigner.Verify(p, E, N).Should().BeTrue();
        p.ReproductionPasses.Should().BeFalse();
    }

    [Fact]
    public void Determinism()
    {
        Build().PublicationHashBlake2b.Should().Be(Build().PublicationHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Public_Url()
    {
        Action a = () => ReplayPublicationSigner.Assemble("", "R", "O", "O", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.replay.publication|public-url-empty");
    }

    [Fact]
    public void Refuses_Non_Https_Public_Url()
    {
        Action a = () => ReplayPublicationSigner.Assemble("http://x", "R", "O", "O", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.replay.publication|public-url-not-https");
    }

    [Fact]
    public void Refuses_Empty_Receipt_Hash()
    {
        Action a = () => ReplayPublicationSigner.Assemble(Url, "", "O", "O", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.replay.publication|receipt-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Original_Hash()
    {
        Action a = () => ReplayPublicationSigner.Assemble(Url, "R", "", "O", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.replay.publication|original-output-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Reproduced_Hash()
    {
        Action a = () => ReplayPublicationSigner.Assemble(Url, "R", "O", "", 1L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.replay.publication|reproduced-output-hash-empty");
    }

    [Fact]
    public void Refuses_Non_Positive_Published_At()
    {
        Action a = () => ReplayPublicationSigner.Assemble(Url, "R", "O", "O", 0L);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ux.replay.publication|published-at-non-positive");
    }

    [Fact]
    public void Tamper_Reproduced_Hash_Breaks_Verify()
    {
        var p = Build();
        ReplayPublicationSigner.Verify(p with { ReproducedOutputHashBlake2b = "ALIEN" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Public_Url_Breaks_Verify()
    {
        var p = Build();
        ReplayPublicationSigner.Verify(p with { PublicUrl = "https://attacker.example" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Verdict_Flip_Breaks_Verify()
    {
        var p = Build();
        ReplayPublicationSigner.Verify(p with { ReproductionPasses = false }, E, N).Should().BeFalse();
    }
}
