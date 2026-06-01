// BCOS-D11 — JourneyAssetReceiptWriter facts (≥6 of the combined ≥10).
//
// Locks:
//   1. WriteWithFixture produces verify-pass + Ns ok reason.
//   2. Determinism: same request → byte-equal ContentHashHex/SignatureHex.
//   3. Any-field flip propagates to ContentHashHex.
//   4. Tamper on AssetSha256Hex → VerifyWithFixture=false.
//   5. Tamper on JourneyRunHash → VerifyWithFixture=false.
//   6. Missing JourneyRunHash → refuse:missing-journey-hash + Ok=false.
//   7. Missing AssetSha256Hex → refuse:missing-sha256.
//   8. Missing AssetId → refuse:missing-asset-id.
//   9. Null request throws.

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class JourneyAssetReceiptWriterTests
{
    private const string Ns = "VL.cog.dir.asset.receipt";
    private static readonly DateTimeOffset T = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static AssetReceiptRequest CleanReq() => new(
        AssetId:        "f1-S1-b1.mp4",
        AssetKind:      "shot.mp4",
        AssetPathHint:  "bharat_media/f1/S1/b1.mp4",
        AssetSha256Hex: "3a1f9b0d4c7e2a5f8d9b1c0e2a3f4b5d6c7e8f9a0b1c2d3e4f50617283940abc",
        JourneyRunHash: "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789",
        ShotId:         "f1-S1-b1",
        WrittenAtUtc:   T);

    [Fact]
    public void WriteWithFixture_VerifyPasses_OkReason()
    {
        var v = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq());
        v.Ok.Should().BeTrue(v.Reason);
        v.Receipt.Should().NotBeNull();
        v.Reason.Should().Be($"{Ns}|ok:f1-S1-b1.mp4:shot.mp4");
        v.Receipt!.ContentHashHex.Length.Should().Be(64);
        v.Receipt.ContentHashHex.Should().MatchRegex("^[0-9a-f]{64}$");
        JourneyAssetReceiptWriter.VerifyWithFixture(v.Receipt).Should().BeTrue();
    }

    [Fact]
    public void Deterministic_ReplayByteEqual()
    {
        var a = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq()).Receipt!;
        var b = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq()).Receipt!;
        a.ContentHashHex.Should().Be(b.ContentHashHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void AnyField_Flip_Propagates_To_ContentHash()
    {
        var a = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq()).Receipt!;
        var flipped = CleanReq() with { AssetPathHint = "bharat_media/f1/S1/b1.mp4.x" };
        var b = JourneyAssetReceiptWriter.WriteWithFixture(flipped).Receipt!;
        b.ContentHashHex.Should().NotBe(a.ContentHashHex);
    }

    [Fact]
    public void Tamper_AssetSha256_FailsVerify()
    {
        var r = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq()).Receipt!;
        var tampered = r with { AssetSha256Hex = new string('0', 64) };
        JourneyAssetReceiptWriter.VerifyWithFixture(tampered).Should().BeFalse();
    }

    [Fact]
    public void Tamper_JourneyRunHash_FailsVerify()
    {
        var r = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq()).Receipt!;
        var tampered = r with { JourneyRunHash = new string('f', 64) };
        JourneyAssetReceiptWriter.VerifyWithFixture(tampered).Should().BeFalse();
    }

    [Fact]
    public void MissingJourneyHash_Refuses_WithNs()
    {
        var v = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq() with { JourneyRunHash = "" });
        v.Ok.Should().BeFalse();
        v.Receipt.Should().BeNull();
        v.Reason.Should().StartWith($"{Ns}|refuse:missing-journey-hash");
    }

    [Fact]
    public void MissingSha256_Refuses_WithNs()
    {
        var v = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq() with { AssetSha256Hex = "" });
        v.Ok.Should().BeFalse();
        v.Reason.Should().StartWith($"{Ns}|refuse:missing-sha256");
    }

    [Fact]
    public void MissingAssetId_Refuses_WithNs()
    {
        var v = JourneyAssetReceiptWriter.WriteWithFixture(CleanReq() with { AssetId = "" });
        v.Ok.Should().BeFalse();
        v.Reason.Should().Be($"{Ns}|refuse:missing-asset-id");
    }

    [Fact]
    public void Null_Request_Throws()
    {
        ((Action)(() => JourneyAssetReceiptWriter.WriteWithFixture(null!)))
            .Should().Throw<ArgumentNullException>();
    }
}
