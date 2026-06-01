// Bharat Cinema OS · N28 Wave N28.2 — D7-new scene-receipt contract.
//
// Seven falsifiable facts pinning the universal substrate
// scene-receipt aggregation (parallel of RenderedShotSigner):
//   1. Canonical bytes are stable for the same input.
//   2. Sign -> VerifyWithFixture round-trips green.
//   3. Aggregation is order-sensitive (reorder fails verify).
//   4. Shot-drop attack rejected by VerifyShots.
//   5. Shot-insert attack rejected by VerifyShots.
//   6. Axis-cell inconsistency across shots throws at Sign.
//   7. Composer-id inconsistency across shots throws at Sign.
//
// Reason-trace Ns: cinema.movie.live.rendered-scene.signer

using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Movie.V1.Live.Receipts;
using Xunit;

namespace StackDiscipline;

public sealed class RenderedSceneSignerContractTests
{
    private const string Ns = "cinema.movie.live.rendered-scene.signer";

    private const string SceneId = "scene-001";

    private static readonly DateTimeOffset StartedAt =
        RenderedFrameReceipt.FixedFixtureUtc;
    private static readonly DateTimeOffset CompletedAt =
        RenderedFrameReceipt.FixedFixtureUtc.AddSeconds(6);

    private static byte[] SyntheticPng(byte seed) =>
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
                     seed, (byte)(seed ^ 0xA5), (byte)(seed + 1),
                     (byte)(seed + 2), (byte)(seed + 3),
                     (byte)(seed + 4), (byte)(seed + 5),
                     (byte)(seed + 6) };

    private static RenderedFrameReceipt MakeFrame(
        AxisCell axis, ISceneComposer composer,
        string relPath, byte seed)
        => RenderedFrameSigner.SignWithFixture(
            axis, composer, relPath, SyntheticPng(seed),
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

    private static RenderedShotReceipt MakeShot(
        AxisCell axis, ISceneComposer composer,
        string shotId, byte seedBase)
    {
        var frames = new List<RenderedFrameReceipt>
        {
            MakeFrame(axis, composer,
                $"shots/{shotId}/frames/frame_0001.png", (byte)(seedBase + 0)),
            MakeFrame(axis, composer,
                $"shots/{shotId}/frames/frame_0002.png", (byte)(seedBase + 1)),
        };
        return RenderedShotSigner.SignWithFixture(
            shotId, axis, composer, frames,
            RenderedShotReceipt.FixedFixtureUtc,
            RenderedShotReceipt.FixedFixtureUtc.AddSeconds(2));
    }

    private static (AxisCell axis, ISceneComposer composer,
                    IReadOnlyList<RenderedShotReceipt> shots)
    Fixture3()
    {
        var axis = NoirUrbanAxisCell.Value;
        var composer = new T9DetectiveRainAlleySceneComposer();
        var shots = new List<RenderedShotReceipt>
        {
            MakeShot(axis, composer, "T9-shot-A", 0x10),
            MakeShot(axis, composer, "T9-shot-B", 0x40),
            MakeShot(axis, composer, "T9-shot-C", 0x80),
        };
        return (axis, composer, shots);
    }

    [Fact(DisplayName = Ns + " | CanonicalBytes is stable for the same input")]
    public void CanonicalBytes_Is_Stable_For_Same_Input()
    {
        var (axis, composer, shots) = Fixture3();
        var chainHex = RenderedSceneSigner.AggregateShotChain(shots);

        var a = RenderedSceneSigner.CanonicalBytes(
            SceneId, axis.StoryAxisTag, axis.NativityAxisTag, axis.FormatAxisTag,
            composer.ComposerId, shots.Count, chainHex,
            StartedAt, CompletedAt);
        var b = RenderedSceneSigner.CanonicalBytes(
            SceneId, axis.StoryAxisTag, axis.NativityAxisTag, axis.FormatAxisTag,
            composer.ComposerId, shots.Count, chainHex,
            StartedAt, CompletedAt);

        a.Should().Equal(b, Ns + "|canonical-bytes-must-be-byte-equal");
    }

    [Fact(DisplayName = Ns + " | Sign then VerifyWithFixture round-trips green")]
    public void Sign_Then_VerifyWithFixture_RoundTrips()
    {
        var (axis, composer, shots) = Fixture3();
        var receipt = RenderedSceneSigner.SignWithFixture(
            SceneId, axis, composer, shots, StartedAt, CompletedAt);

        receipt.SceneId.Should().Be(SceneId);
        receipt.ShotCount.Should().Be(3);
        receipt.StoryAxisTag.Should().Be(axis.StoryAxisTag);
        receipt.ComposerId.Should().Be(composer.ComposerId);

        RenderedSceneSigner.VerifyWithFixture(receipt)
            .Should().BeTrue(Ns + "|round-trip-must-verify");
        RenderedSceneSigner.VerifyShots(receipt, shots)
            .Should().BeTrue(Ns + "|shot-chain-must-match-original");
    }

    [Fact(DisplayName = Ns + " | Shot reorder must fail VerifyShots")]
    public void Aggregation_Order_Sensitive()
    {
        var (axis, composer, shots) = Fixture3();
        var receipt = RenderedSceneSigner.SignWithFixture(
            SceneId, axis, composer, shots, StartedAt, CompletedAt);

        var reordered = new List<RenderedShotReceipt>
        {
            shots[0], shots[2], shots[1]
        };

        RenderedSceneSigner.VerifyShots(receipt, reordered)
            .Should().BeFalse(Ns + "|reorder-attack-must-reject");
    }

    [Fact(DisplayName = Ns + " | Shot drop must fail VerifyShots")]
    public void Shot_Drop_Must_Fail_Verify()
    {
        var (axis, composer, shots) = Fixture3();
        var receipt = RenderedSceneSigner.SignWithFixture(
            SceneId, axis, composer, shots, StartedAt, CompletedAt);

        var dropped = new List<RenderedShotReceipt> { shots[0], shots[1] };

        RenderedSceneSigner.VerifyShots(receipt, dropped)
            .Should().BeFalse(Ns + "|shot-drop-attack-must-reject");
    }

    [Fact(DisplayName = Ns + " | Shot insert must fail VerifyShots")]
    public void Shot_Insert_Must_Fail_Verify()
    {
        var (axis, composer, shots) = Fixture3();
        var receipt = RenderedSceneSigner.SignWithFixture(
            SceneId, axis, composer, shots, StartedAt, CompletedAt);

        var extra = MakeShot(axis, composer, "T9-shot-Z", 0xC0);
        var inflated = new List<RenderedShotReceipt>
        {
            shots[0], shots[1], shots[2], extra
        };

        RenderedSceneSigner.VerifyShots(receipt, inflated)
            .Should().BeFalse(Ns + "|shot-insert-attack-must-reject");
    }

    [Fact(DisplayName = Ns + " | Axis-cell inconsistency across shots throws at Sign")]
    public void Axis_Cell_Inconsistency_Across_Shots_Throws_At_Sign()
    {
        var noir = NoirUrbanAxisCell.Value;
        var noirComposer = new T9DetectiveRainAlleySceneComposer();
        var scifi = SciFiCorridorAxisCell.Value;
        var scifiComposer = new T14SciFiCorridorBreachSceneComposer();

        var mixed = new List<RenderedShotReceipt>
        {
            MakeShot(noir,  noirComposer,  "T9-shot-A",  0x10),
            MakeShot(scifi, scifiComposer, "T14-shot-A", 0x40),
        };

        var act = () => RenderedSceneSigner.SignWithFixture(
            SceneId, noir, noirComposer, mixed, StartedAt, CompletedAt);

        act.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain("axis-cell-mismatch",
                Ns + "|axis-cell-mismatch-must-throw-not-silently-sign");
    }

    [Fact(DisplayName = Ns + " | Composer-id inconsistency across shots throws at Sign")]
    public void Composer_Inconsistency_Across_Shots_Throws_At_Sign()
    {
        var axis = NoirUrbanAxisCell.Value;
        var noirComposer = new T9DetectiveRainAlleySceneComposer();

        var legit = MakeShot(axis, noirComposer, "T9-shot-A", 0x10);
        var forged = legit with { ComposerId = "stranger-composer" };

        var mixed = new List<RenderedShotReceipt> { legit, forged };

        var act = () => RenderedSceneSigner.SignWithFixture(
            SceneId, axis, noirComposer, mixed, StartedAt, CompletedAt);

        act.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain("composer-mismatch",
                Ns + "|composer-mismatch-must-throw-not-silently-sign");
    }
}
