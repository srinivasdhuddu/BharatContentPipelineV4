// Bharat Cinema OS · N26 Wave N26.2 — D2 universality (noir tenant).
//
// Two falsifiable facts:
//   1. RenderedFrameSigner round-trips with the T9 noir-urban
//      (AxisCell + ISceneComposer) pair — proves the signer is
//      genuinely universal substrate, not accidentally T14-coupled.
//   2. A receipt signed for T14 with its StoryAxisTag swapped to
//      "T9-detective-rain-alley" must FAIL verify — proves receipts
//      are cryptographically domain-bound (cross-tenant forgery is
//      rejected).
//
// Reason-trace Ns: cinema.movie.live.rendered-frame.signer.noir-universality

using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Movie.V1.Live.Receipts;
using Xunit;

namespace StackDiscipline;

public sealed class RenderedFrameSignerNoirUniversalityContractTests
{
    private const string Ns = "cinema.movie.live.rendered-frame.signer.noir-universality";

    private static byte[] SyntheticPng() =>
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
                     0x10, 0x20, 0x30, 0x40, 0x50, 0x60, 0x70, 0x80 };

    [Fact(DisplayName = Ns + " | Signer round-trips with T9 noir AxisCell + composer (proves universality)")]
    public void Signer_RoundTrips_With_T9_Noir_AxisCell_And_Composer()
    {
        var noirAxis = NoirUrbanAxisCell.Value;
        var noirComposer = new T9DetectiveRainAlleySceneComposer();

        var receipt = RenderedFrameSigner.SignWithFixture(
            noirAxis, noirComposer,
            "frames/frame_0001.png", SyntheticPng(),
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

        RenderedFrameSigner.VerifyWithFixture(receipt)
            .Should().BeTrue(Ns + "|t9-receipt-must-verify-under-fixture");
        RenderedFrameSigner.VerifyFrameBytes(receipt, SyntheticPng())
            .Should().BeTrue(Ns + "|t9-frame-hash-must-match-original");

        receipt.StoryAxisTag.Should().Be("T9-detective-rain-alley",
            Ns + "|t9-story-axis-must-bind");
        receipt.NativityAxisTag.Should().Be("N9-neutral-urban-english",
            Ns + "|t9-nativity-axis-must-bind");
        receipt.ComposerId.Should().Be("t9-detective-rain-alley",
            Ns + "|t9-composer-id-must-bind");
    }

    [Fact(DisplayName = Ns + " | Cross-tenant tamper (T14 receipt -> T9 axis) must fail verify")]
    public void CrossTenant_Tamper_T14_To_T9_Must_Fail_Verify()
    {
        var t14Axis = SciFiCorridorAxisCell.Value;
        var t14Composer = new T14SciFiCorridorBreachSceneComposer();

        var t14Receipt = RenderedFrameSigner.SignWithFixture(
            t14Axis, t14Composer,
            "frames/frame_0001.png", SyntheticPng(),
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

        RenderedFrameSigner.VerifyWithFixture(t14Receipt)
            .Should().BeTrue(Ns + "|t14-baseline-must-verify-before-tamper");

        // Cross-domain forge attempt: swap StoryAxisTag to T9.
        var crossTampered = t14Receipt with
        {
            StoryAxisTag = "T9-detective-rain-alley"
        };
        RenderedFrameSigner.VerifyWithFixture(crossTampered)
            .Should().BeFalse(Ns + "|cross-tenant-story-swap-must-reject");

        // Even more aggressive: swap all three axis fields to T9 triple.
        var fullCrossTampered = t14Receipt with
        {
            StoryAxisTag    = "T9-detective-rain-alley",
            NativityAxisTag = "N9-neutral-urban-english",
            ComposerId      = "t9-detective-rain-alley"
        };
        RenderedFrameSigner.VerifyWithFixture(fullCrossTampered)
            .Should().BeFalse(Ns + "|full-cross-tenant-rebrand-must-reject");
    }
}
