// Bharat Cinema OS · N25 Wave N25.2 — RenderedFrameSigner contract.
//
// Six falsifiable facts:
//   1. CanonicalBytes is byte-stable for fixed inputs (versioned schema).
//   2. SignWithFixture round-trips through VerifyWithFixture.
//   3. Verify fails when the frame-hash field is mutated post-sign.
//   4. Verify fails when the StoryAxisTag field is mutated post-sign.
//   5. Verify fails when the ComposerId field is mutated post-sign.
//   6. Signer source contains zero pilot vocabulary tokens
//      (universal-substrate seam-purity check).
//
// Plus a bonus 7th: VerifyFrameBytes catches PNG byte tamper.
//
// Reason-trace Ns: cinema.movie.live.rendered-frame.signer.contract

using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;
using SharedLibrary.Intelligence.Movie.V1.Live.Receipts;
using Xunit;

namespace StackDiscipline;

public sealed class RenderedFrameSignerContractTests
{
    private const string Ns = "cinema.movie.live.rendered-frame.signer.contract";

    private static AxisCell SciFi() => SciFiCorridorAxisCell.Value;
    private static T14SciFiCorridorBreachSceneComposer Composer() => new();
    private static byte[] SyntheticPng() =>
        // 8-byte PNG magic + 8 bytes of deterministic body bytes
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
                     0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 };

    [Fact(DisplayName = Ns + " | CanonicalBytes is byte-stable for fixed inputs")]
    public void CanonicalBytes_Is_Stable()
    {
        var a = RenderedFrameSigner.CanonicalBytes(
            "T14-scifi-corridor-breach", "N14-neutral-corridor-english",
            "F1-full-3d-runtime-cinema", "t14-scifi-corridor-breach",
            "frames/frame_0001.png", 44132L,
            "aabbccddeeff",
            320, 180, 1,
            RenderedFrameReceipt.FixedFixtureUtc);
        var b = RenderedFrameSigner.CanonicalBytes(
            "T14-scifi-corridor-breach", "N14-neutral-corridor-english",
            "F1-full-3d-runtime-cinema", "t14-scifi-corridor-breach",
            "frames/frame_0001.png", 44132L,
            "aabbccddeeff",
            320, 180, 1,
            RenderedFrameReceipt.FixedFixtureUtc);
        a.Should().Equal(b, Ns + "|canonical-bytes-must-be-deterministic");

        var text = Encoding.UTF8.GetString(a);
        text.Should().StartWith(RenderedFrameReceipt.SchemaTag + "|",
            Ns + "|canonical-must-be-schema-versioned");
    }

    [Fact(DisplayName = Ns + " | SignWithFixture round-trips VerifyWithFixture")]
    public void Sign_Then_Verify_RoundTrip()
    {
        var receipt = RenderedFrameSigner.SignWithFixture(
            SciFi(), Composer(),
            "frames/frame_0001.png", SyntheticPng(),
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

        RenderedFrameSigner.VerifyWithFixture(receipt)
            .Should().BeTrue(Ns + "|fixture-sign-must-verify");
        RenderedFrameSigner.VerifyFrameBytes(receipt, SyntheticPng())
            .Should().BeTrue(Ns + "|frame-hash-must-match-original-bytes");

        receipt.StoryAxisTag.Should().Be("T14-scifi-corridor-breach");
        receipt.ComposerId.Should().Be("t14-scifi-corridor-breach");
        receipt.FrameBytes.Should().Be(SyntheticPng().LongLength);
    }

    [Fact(DisplayName = Ns + " | Verify fails on frame-hash tamper")]
    public void Verify_Fails_On_FrameHash_Tamper()
    {
        var receipt = RenderedFrameSigner.SignWithFixture(
            SciFi(), Composer(),
            "frames/frame_0001.png", SyntheticPng(),
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

        var tampered = receipt with { FrameHashBlake2bHex = "ff" + receipt.FrameHashBlake2bHex.Substring(2) };
        RenderedFrameSigner.VerifyWithFixture(tampered)
            .Should().BeFalse(Ns + "|frame-hash-tamper-must-reject");
    }

    [Fact(DisplayName = Ns + " | Verify fails on axis-cell tamper")]
    public void Verify_Fails_On_AxisCell_Tamper()
    {
        var receipt = RenderedFrameSigner.SignWithFixture(
            SciFi(), Composer(),
            "frames/frame_0001.png", SyntheticPng(),
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

        var tampered = receipt with { StoryAxisTag = "T9-detective-rain-alley" };
        RenderedFrameSigner.VerifyWithFixture(tampered)
            .Should().BeFalse(Ns + "|story-axis-tamper-must-reject");

        var tampered2 = receipt with { NativityAxisTag = "N9-neutral-urban-english" };
        RenderedFrameSigner.VerifyWithFixture(tampered2)
            .Should().BeFalse(Ns + "|nativity-axis-tamper-must-reject");
    }

    [Fact(DisplayName = Ns + " | Verify fails on composer-id tamper")]
    public void Verify_Fails_On_ComposerId_Tamper()
    {
        var receipt = RenderedFrameSigner.SignWithFixture(
            SciFi(), Composer(),
            "frames/frame_0001.png", SyntheticPng(),
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

        var tampered = receipt with { ComposerId = "t9-detective-rain-alley" };
        RenderedFrameSigner.VerifyWithFixture(tampered)
            .Should().BeFalse(Ns + "|composer-id-tamper-must-reject");
    }

    [Fact(DisplayName = Ns + " | VerifyFrameBytes catches PNG byte tamper")]
    public void VerifyFrameBytes_Catches_Byte_Tamper()
    {
        var original = SyntheticPng();
        var receipt = RenderedFrameSigner.SignWithFixture(
            SciFi(), Composer(),
            "frames/frame_0001.png", original,
            320, 180, 1, RenderedFrameReceipt.FixedFixtureUtc);

        var tampered = (byte[])original.Clone();
        tampered[15] ^= 0xFF; // flip last body byte
        RenderedFrameSigner.VerifyFrameBytes(receipt, tampered)
            .Should().BeFalse(Ns + "|frame-bytes-tamper-must-reject");
        RenderedFrameSigner.VerifyFrameBytes(receipt, original)
            .Should().BeTrue(Ns + "|original-bytes-must-match");
    }

    [Fact(DisplayName = Ns + " | Signer source is pilot-vocabulary-free")]
    public void Signer_Source_Is_Pilot_Vocabulary_Free()
    {
        var path = Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Movie", "V1", "Live",
            "Receipts", "RenderedFrameSigner.cs");
        File.Exists(path).Should().BeTrue(Ns + "|signer-source-missing");

        var regex = new Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            RegexOptions.IgnoreCase);

        var text = File.ReadAllText(path);
        var match = regex.Match(text);
        match.Success.Should().BeFalse(
            Ns + "|signer-must-be-universal-substrate|found=" + match.Value);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("repo-root-not-found");
    }
}
