// BCOS-D11 — YouTubeMasterSigner facts (≥4 of the combined ≥10).
//
// Locks:
//   1. SignWithFixture produces verify-pass + Ns ok reason.
//   2. Tag-order-sensitive: re-ordering tags flips ContentHashHex (per
//      "we do not silently re-sort" doctrine).
//   3. Tamper on Mp4Sha256Hex → VerifyWithFixture=false.
//   4. Missing JourneyRunHash → refuse:missing-journey-hash + Ok=false.
//   5. Missing Mp4Sha256Hex → refuse:missing-mp4-sha256.
//   6. Null request throws.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class YouTubeMasterSignerTests
{
    private const string Ns = "VL.cog.dir.youtube.master";
    private static readonly DateTimeOffset T = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static YouTubeMasterRequest CleanReq() => new(
        Title:          "Chennai 4:30 — Bharat Cinema OS Film #1",
        Description:    "Generated entirely by the deterministic Bharat pipeline.",
        Tags:           new[] { "bharat", "cinema", "deterministic", "ai" },
        Mp4Sha256Hex:   "3a1f9b0d4c7e2a5f8d9b1c0e2a3f4b5d6c7e8f9a0b1c2d3e4f50617283940abc",
        JourneyRunHash: "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789",
        MasteredAtUtc:  T);

    [Fact]
    public void SignWithFixture_VerifyPasses_OkReason()
    {
        var v = YouTubeMasterSigner.SignWithFixture(CleanReq());
        v.Ok.Should().BeTrue(v.Reason);
        v.Master.Should().NotBeNull();
        v.Reason.Should().Be($"{Ns}|ok:tags=4");
        v.Master!.ContentHashHex.Length.Should().Be(64);
        v.Master.ContentHashHex.Should().MatchRegex("^[0-9a-f]{64}$");
        YouTubeMasterSigner.VerifyWithFixture(v.Master).Should().BeTrue();
    }

    [Fact]
    public void TagOrder_IsSignificant()
    {
        var a = YouTubeMasterSigner.SignWithFixture(CleanReq()).Master!;
        var reordered = CleanReq() with
        {
            Tags = new[] { "deterministic", "bharat", "ai", "cinema" }
        };
        var b = YouTubeMasterSigner.SignWithFixture(reordered).Master!;
        b.ContentHashHex.Should().NotBe(a.ContentHashHex);
    }

    [Fact]
    public void Tamper_Mp4Sha256_FailsVerify()
    {
        var m = YouTubeMasterSigner.SignWithFixture(CleanReq()).Master!;
        var tampered = m with { Mp4Sha256Hex = new string('0', 64) };
        YouTubeMasterSigner.VerifyWithFixture(tampered).Should().BeFalse();
    }

    [Fact]
    public void MissingJourneyHash_Refuses_WithNs()
    {
        var v = YouTubeMasterSigner.SignWithFixture(CleanReq() with { JourneyRunHash = "" });
        v.Ok.Should().BeFalse();
        v.Master.Should().BeNull();
        v.Reason.Should().Be($"{Ns}|refuse:missing-journey-hash");
    }

    [Fact]
    public void MissingMp4Sha256_Refuses_WithNs()
    {
        var v = YouTubeMasterSigner.SignWithFixture(CleanReq() with { Mp4Sha256Hex = "" });
        v.Ok.Should().BeFalse();
        v.Reason.Should().Be($"{Ns}|refuse:missing-mp4-sha256");
    }

    [Fact]
    public void Null_Request_Throws()
    {
        ((Action)(() => YouTubeMasterSigner.SignWithFixture(null!)))
            .Should().Throw<ArgumentNullException>();
    }
}
