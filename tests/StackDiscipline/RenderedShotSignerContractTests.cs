// Bharat Cinema OS · N27 Wave N27.2 — D5-future shot-receipt contract.
//
// Seven falsifiable facts pinning the universal substrate
// shot-receipt aggregation:
//   1. Canonical bytes are stable for the same input.
//   2. Sign -> VerifyWithFixture round-trips green.
//   3. Aggregation is order-sensitive (reorder fails verify).
//   4. Frame-drop attack rejected by VerifyFrames.
//   5. Frame-insert attack rejected by VerifyFrames.
//   6. Axis-cell inconsistency across frames throws at Sign.
//   7. Composer-id inconsistency across frames throws at Sign.
//
// Reason-trace Ns: cinema.movie.live.rendered-shot.signer

using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Movie.V1.Live.Receipts;
using Xunit;

namespace StackDiscipline;

public sealed class RenderedShotSignerContractTests
{
    private const string Ns = "cinema.movie.live.rendered-shot.signer";

    private const string ShotId = "shot-001";

    private static readonly DateTimeOffset StartedAt =
        RenderedFrameReceipt.FixedFixtureUtc;
    private static readonly DateTimeOffset CompletedAt =
        RenderedFrameReceipt.FixedFixtureUtc.AddSeconds(2);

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

    private static (AxisCell axis, ISceneComposer composer,
                    IReadOnlyList<RenderedFrameReceipt> frames)
    Fixture3()
    {
        var axis = NoirUrbanAxisCell.Value;
        var composer = new T9DetectiveRainAlleySceneComposer();
        var frames = new List<RenderedFrameReceipt>
        {
            MakeFrame(axis, composer, "frames/frame_0001.png", 0x10),
            MakeFrame(axis, composer, "frames/frame_0002.png", 0x20),
            MakeFrame(axis, composer, "frames/frame_0003.png", 0x30),
        };
        return (axis, composer, frames);
    }

    [Fact(DisplayName = Ns + " | CanonicalBytes is stable for the same input")]
    public void CanonicalBytes_Is_Stable_For_Same_Input()
    {
        var (axis, composer, frames) = Fixture3();
        var chainHex = RenderedShotSigner.AggregateFrameChain(frames);

        var a = RenderedShotSigner.CanonicalBytes(
            ShotId, axis.StoryAxisTag, axis.NativityAxisTag, axis.FormatAxisTag,
            composer.ComposerId, frames.Count, chainHex,
            StartedAt, CompletedAt);
        var b = RenderedShotSigner.CanonicalBytes(
            ShotId, axis.StoryAxisTag, axis.NativityAxisTag, axis.FormatAxisTag,
            composer.ComposerId, frames.Count, chainHex,
            StartedAt, CompletedAt);

        a.Should().Equal(b, Ns + "|canonical-bytes-must-be-byte-equal");
    }

    [Fact(DisplayName = Ns + " | Sign then VerifyWithFixture round-trips green")]
    public void Sign_Then_VerifyWithFixture_RoundTrips()
    {
        var (axis, composer, frames) = Fixture3();
        var receipt = RenderedShotSigner.SignWithFixture(
            ShotId, axis, composer, frames, StartedAt, CompletedAt);

        receipt.ShotId.Should().Be(ShotId);
        receipt.FrameCount.Should().Be(3);
        receipt.StoryAxisTag.Should().Be(axis.StoryAxisTag);
        receipt.ComposerId.Should().Be(composer.ComposerId);

        RenderedShotSigner.VerifyWithFixture(receipt)
            .Should().BeTrue(Ns + "|round-trip-must-verify");
        RenderedShotSigner.VerifyFrames(receipt, frames)
            .Should().BeTrue(Ns + "|frame-chain-must-match-original");
    }

    [Fact(DisplayName = Ns + " | Frame reorder must fail VerifyFrames")]
    public void Aggregation_Order_Sensitive()
    {
        var (axis, composer, frames) = Fixture3();
        var receipt = RenderedShotSigner.SignWithFixture(
            ShotId, axis, composer, frames, StartedAt, CompletedAt);

        var reordered = new List<RenderedFrameReceipt>
        {
            frames[0], frames[2], frames[1]
        };

        RenderedShotSigner.VerifyFrames(receipt, reordered)
            .Should().BeFalse(Ns + "|reorder-attack-must-reject");
    }

    [Fact(DisplayName = Ns + " | Frame drop must fail VerifyFrames")]
    public void Frame_Drop_Must_Fail_Verify()
    {
        var (axis, composer, frames) = Fixture3();
        var receipt = RenderedShotSigner.SignWithFixture(
            ShotId, axis, composer, frames, StartedAt, CompletedAt);

        var dropped = new List<RenderedFrameReceipt> { frames[0], frames[1] };

        RenderedShotSigner.VerifyFrames(receipt, dropped)
            .Should().BeFalse(Ns + "|frame-drop-attack-must-reject");
    }

    [Fact(DisplayName = Ns + " | Frame insert must fail VerifyFrames")]
    public void Frame_Insert_Must_Fail_Verify()
    {
        var (axis, composer, frames) = Fixture3();
        var receipt = RenderedShotSigner.SignWithFixture(
            ShotId, axis, composer, frames, StartedAt, CompletedAt);

        var extra = MakeFrame(axis, composer, "frames/frame_0099.png", 0x77);
        var inflated = new List<RenderedFrameReceipt>
        {
            frames[0], frames[1], frames[2], extra
        };

        RenderedShotSigner.VerifyFrames(receipt, inflated)
            .Should().BeFalse(Ns + "|frame-insert-attack-must-reject");
    }

    [Fact(DisplayName = Ns + " | Axis-cell inconsistency across frames throws at Sign")]
    public void Axis_Cell_Inconsistency_Across_Frames_Throws_At_Sign()
    {
        var noir = NoirUrbanAxisCell.Value;
        var noirComposer = new T9DetectiveRainAlleySceneComposer();
        var scifi = SciFiCorridorAxisCell.Value;
        var scifiComposer = new T14SciFiCorridorBreachSceneComposer();

        // Two T9-signed frames + one T14-signed frame — mixed axis cells.
        var mixed = new List<RenderedFrameReceipt>
        {
            MakeFrame(noir,  noirComposer,  "frames/frame_0001.png", 0x10),
            MakeFrame(scifi, scifiComposer, "frames/frame_0002.png", 0x20),
        };

        var act = () => RenderedShotSigner.SignWithFixture(
            ShotId, noir, noirComposer, mixed, StartedAt, CompletedAt);

        act.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain("axis-cell-mismatch",
                Ns + "|axis-cell-mismatch-must-throw-not-silently-sign");
    }

    [Fact(DisplayName = Ns + " | Composer-id inconsistency across frames throws at Sign")]
    public void Composer_Inconsistency_Across_Frames_Throws_At_Sign()
    {
        var axis = NoirUrbanAxisCell.Value;
        var noirComposer = new T9DetectiveRainAlleySceneComposer();

        // Forge: take a real T9 frame receipt and mutate its
        // ComposerId to a stranger via record `with`. Axis still
        // matches because both T9 and (hypothetical) other share
        // NoirUrbanAxisCell — only the ComposerId disagrees.
        var legit = MakeFrame(axis, noirComposer, "frames/frame_0001.png", 0x10);
        var forged = legit with { ComposerId = "stranger-composer" };

        var mixed = new List<RenderedFrameReceipt> { legit, forged };

        var act = () => RenderedShotSigner.SignWithFixture(
            ShotId, axis, noirComposer, mixed, StartedAt, CompletedAt);

        act.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().Contain("composer-mismatch",
                Ns + "|composer-mismatch-must-throw-not-silently-sign");
    }
}
