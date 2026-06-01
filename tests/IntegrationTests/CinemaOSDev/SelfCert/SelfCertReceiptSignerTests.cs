// Bharat Cinema OS · Stage-1 Development · E0.5.S1 tests — Self-Cert
// receipt signer round-trip + tamper-test. Mirrors the kernel
// RecipeSigner contract — one verifier code path across the product.

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S1")]
public sealed class SelfCertReceiptSignerTests
{
    // Charter test triple — same numbers as Innovation-Lock fixtures.
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static SelfCertReceipt SampleUnsigned() => new(
        Schema: SelfCertReceipt.SchemaTag,
        JobId: "job-s1-fixture",
        StageId: "stage-s1-fixture",
        Seed: 7L,
        PerAxis: ImmutableArray.Create(
            new SelfCertVerdict(SelfCertAxis.VideoMotionEnergy, 0.42, 0.02, SelfCertAxis.VerdictPass,
                SelfCertAxis.Reason(SelfCertAxis.VideoMotionEnergy, "score=0.42")),
            new SelfCertVerdict(SelfCertAxis.AudioLufs, -16.0, -14.0, SelfCertAxis.VerdictPass,
                SelfCertAxis.Reason(SelfCertAxis.AudioLufs, "lufs=-16"))),
        RegenAttempts: 0,
        FinalVerdict: SelfCertAxis.AggregatePass,
        Mp4Sha256Hex: "ABCDEF0123456789",
        ContentHashBlake2b: "",
        SignatureHex: "",
        Reason: "cinema.dev.selfcert.receipt|fixture");

    [Fact]
    public void Sign_Populates_Hash_And_Signature()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);

        Assert.False(string.IsNullOrEmpty(signed.ContentHashBlake2b));
        Assert.False(string.IsNullOrEmpty(signed.SignatureHex));
        Assert.Equal(64, signed.ContentHashBlake2b.Length); // 32 bytes hex
    }

    [Fact]
    public void Verify_Returns_True_For_Freshly_Signed()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        Assert.True(SelfCertReceiptSigner.Verify(signed, E, N));
    }

    [Fact]
    public void Verify_Returns_False_When_PerAxis_Score_Tampered()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var tamperedAxis = signed.PerAxis[0] with { Score = 0.99 };
        var tampered = signed with { PerAxis = signed.PerAxis.SetItem(0, tamperedAxis) };

        Assert.False(SelfCertReceiptSigner.Verify(tampered, E, N));
    }

    [Fact]
    public void Verify_Returns_False_When_Mp4_Sha_Tampered()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var tampered = signed with { Mp4Sha256Hex = "DEADBEEFDEADBEEF" };
        Assert.False(SelfCertReceiptSigner.Verify(tampered, E, N));
    }

    [Fact]
    public void Verify_Returns_False_When_Final_Verdict_Tampered()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var tampered = signed with { FinalVerdict = SelfCertAxis.AggregateFail };
        Assert.False(SelfCertReceiptSigner.Verify(tampered, E, N));
    }

    [Fact]
    public void Verify_Returns_False_When_Signature_Replaced_With_Zeros()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var tampered = signed with { SignatureHex = "00" };
        Assert.False(SelfCertReceiptSigner.Verify(tampered, E, N));
    }

    [Fact]
    public void Verify_Returns_False_When_Hash_Tampered()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        // Flip one nibble in the stored hash.
        var ch = signed.ContentHashBlake2b;
        var tamperedHash = (ch[0] == '0' ? "1" : "0") + ch.Substring(1);
        var tampered = signed with { ContentHashBlake2b = tamperedHash };
        Assert.False(SelfCertReceiptSigner.Verify(tampered, E, N));
    }

    [Fact]
    public void CanonicalJson_Is_Byte_Equal_Across_Two_Calls()
    {
        var receipt = SampleUnsigned();
        var a = SelfCertReceiptSigner.CanonicalJson(receipt);
        var b = SelfCertReceiptSigner.CanonicalJson(receipt);
        Assert.Equal(a, b);
    }

    [Fact]
    public void CanonicalJson_Strips_Hash_And_Signature()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var bytes = SelfCertReceiptSigner.CanonicalJson(signed);
        var json = Encoding.UTF8.GetString(bytes);

        // The hash + signature fields appear as empty strings in canonical form.
        Assert.Contains("\"ContentHashBlake2b\":\"\"", json);
        Assert.Contains("\"SignatureHex\":\"\"", json);
    }

    [Fact]
    public void CanonicalJson_Has_No_Whitespace()
    {
        var bytes = SelfCertReceiptSigner.CanonicalJson(SampleUnsigned());
        var json = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("\n", json);
        Assert.DoesNotContain("  ", json);
    }

    [Fact]
    public void Two_Sign_Calls_Same_Inputs_Produce_Same_Signature()
    {
        var a = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var b = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);

        Assert.Equal(a.ContentHashBlake2b, b.ContentHashBlake2b);
        Assert.Equal(a.SignatureHex, b.SignatureHex);
    }

    [Fact]
    public void Verify_Empty_Hash_Returns_False()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var stripped = signed with { ContentHashBlake2b = "" };
        Assert.False(SelfCertReceiptSigner.Verify(stripped, E, N));
    }

    [Fact]
    public void Verify_Empty_Signature_Returns_False()
    {
        var signed = SelfCertReceiptSigner.Sign(SampleUnsigned(), D, E, N);
        var stripped = signed with { SignatureHex = "" };
        Assert.False(SelfCertReceiptSigner.Verify(stripped, E, N));
    }

    [Fact]
    public void Receipt_Schema_Tag_Is_V1()
    {
        Assert.Equal("cinema.selfcert.receipt.v1", SelfCertReceipt.SchemaTag);
    }
}
