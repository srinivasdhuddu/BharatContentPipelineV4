// E6.A3 — Asset ledger signer tests (KAN-215).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Ledger;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A3")]
public class AssetLedgerSignerTests
{
    // Charter triple — same fixture used by SelfCertReceiptSigner tests.
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static AssetLedgerEntry Sample(string dedupKey = "rig|ABCDEF") => new(
        Schema: AssetLedgerEntry.SchemaTag,
        DedupKey: dedupKey,
        Kind: AssetKind3D.Rig,
        ContentSha256Hex: new string('A', 64),
        SourceUri: "https://polyhaven.com/asset/test_rig",
        LicenseTag: "CC0-1.0",
        SizeBytes: 12345L,
        ContentHashBlake2b: "",
        SignatureHex: "",
        Reason: "test-entry");

    [Fact]
    public void CanonicalJson_Strips_Hash_And_Sig()
    {
        var entry = Sample() with { ContentHashBlake2b = "DEAD", SignatureHex = "BEEF" };
        var bytes = AssetLedgerSigner.CanonicalJson(entry);
        var json = System.Text.Encoding.UTF8.GetString(bytes);
        json.Should().NotContain("DEAD");
        json.Should().NotContain("BEEF");
        json.Should().Contain(AssetLedgerEntry.SchemaTag);
    }

    [Fact]
    public void CanonicalJson_IsByteEqual_ForIdenticalInputs()
    {
        var a = AssetLedgerSigner.CanonicalJson(Sample());
        var b = AssetLedgerSigner.CanonicalJson(Sample());
        a.Should().Equal(b);
    }

    [Fact]
    public void Sign_Then_Verify_Roundtrip_True()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        AssetLedgerSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Verify_EmptyHash_False()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var stripped = signed with { ContentHashBlake2b = "" };
        AssetLedgerSigner.Verify(stripped, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_EmptySig_False()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var stripped = signed with { SignatureHex = "" };
        AssetLedgerSigner.Verify(stripped, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_DedupKey_FailsVerify()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var tampered = signed with { DedupKey = "rig|FFFFFF" };
        AssetLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_ContentSha_FailsVerify()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var tampered = signed with { ContentSha256Hex = new string('B', 64) };
        AssetLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_LicenseTag_FailsVerify()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var tampered = signed with { LicenseTag = "ARR-2026" };
        AssetLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_SizeBytes_FailsVerify()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var tampered = signed with { SizeBytes = 99999L };
        AssetLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_SourceUri_FailsVerify()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var tampered = signed with { SourceUri = "https://evil.example/asset" };
        AssetLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Kind_FailsVerify()
    {
        var signed = AssetLedgerSigner.Sign(Sample(), D, E, N);
        var tampered = signed with { Kind = AssetKind3D.Prop };
        AssetLedgerSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_NullEntry_Throws()
    {
        FluentActions.Invoking(() => AssetLedgerSigner.Verify(null!, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Sign_NullEntry_Throws()
    {
        FluentActions.Invoking(() => AssetLedgerSigner.Sign(null!, D, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void CanonicalJson_NullEntry_Throws()
    {
        FluentActions.Invoking(() => AssetLedgerSigner.CanonicalJson(null!))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Reason_Helper_PrefixesNs()
    {
        AssetLedgerSigner.Reason("ok").Should().Be("cinema.assets.real.ledger.sign|ok");
    }
}
