// P1.10 — Tests for MotifAssetManifestReceipt schema + signer.
// Reason-trace Ns: cinema.prelaunch.motif-library.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.MotifAssets;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.MotifAssets;

[Trait("Phase", "Prelaunch-P1.10-MotifLibrary")]
public sealed class MotifAssetManifestReceiptTests
{
    public const string Ns = "cinema.prelaunch.motif-library";

    // Charter triple
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static MotifAssetManifestReceipt Draft(
        int? entryCount = null,
        string[]? motifIds = null)
        => new(
            Schema:              MotifAssetManifestReceipt.SchemaTag,
            ManifestVersion:     "1.0.0",
            EntryCount:          entryCount ?? 8,
            ManifestHashBlake2b: "ABCD1234EF",
            PublishedAtUtcIso:   "2026-05-14T00:00:00Z",
            OperatorId:          "ops-charter",
            MotifIds:            motifIds ?? new[]
            {
                "anger.brass", "calm.river", "fear.tremor", "grief.still",
                "hope.dawn", "joy.bound", "tension.coil", "wonder.arc",
            },
            ContentHashBlake2b:  "",
            SignatureHex:        "");

    [Fact(DisplayName = Ns + " | schema tag is pinned (cinema.bgm.motif-manifest.v1)")]
    public void Schema_Is_Pinned()
    {
        MotifAssetManifestReceipt.SchemaTag.Should().Be("cinema.bgm.motif-manifest.v1");
        MotifAssetManifest.SchemaTag       .Should().Be("cinema.bgm.motif-manifest.v1");
    }

    [Fact(DisplayName = Ns + " | signer Ns matches the locked plan")]
    public void Signer_Ns_Is_Pinned()
        => MotifAssetManifestReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = MotifAssetManifestReceiptSigner.Sign(Draft(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        MotifAssetManifestReceiptSigner.Verify(signed, E, N)
            .Should().BeTrue(Ns + "|round-trip-verify-failed");
    }

    [Fact(DisplayName = Ns + " | tampered EntryCount fails verify")]
    public void Tampered_EntryCount_Fails_Verify()
    {
        var signed   = MotifAssetManifestReceiptSigner.Sign(Draft(), D, E, N);
        var tampered = signed with { EntryCount = 999 };
        MotifAssetManifestReceiptSigner.Verify(tampered, E, N)
            .Should().BeFalse(Ns + "|tampered-entry-count-verifies");
    }

    [Fact(DisplayName = Ns + " | tampered ManifestHash fails verify")]
    public void Tampered_ManifestHash_Fails_Verify()
    {
        var signed   = MotifAssetManifestReceiptSigner.Sign(Draft(), D, E, N);
        var tampered = signed with { ManifestHashBlake2b = "DEADBEEF" };
        MotifAssetManifestReceiptSigner.Verify(tampered, E, N)
            .Should().BeFalse(Ns + "|tampered-manifest-hash-verifies");
    }

    [Fact(DisplayName = Ns + " | tampered MotifIds order does NOT break verify (Ordinal sort canonical)")]
    public void Reordered_MotifIds_Still_Verifies()
    {
        var signed     = MotifAssetManifestReceiptSigner.Sign(Draft(), D, E, N);
        var reordered  = signed with
        {
            MotifIds = new[]
            {
                "wonder.arc", "tension.coil", "joy.bound", "hope.dawn",
                "grief.still", "fear.tremor", "calm.river", "anger.brass",
            },
        };
        // Re-sign to refresh ContentHashBlake2b; signature should be identical
        var resigned = MotifAssetManifestReceiptSigner.Sign(reordered, D, E, N);
        resigned.ContentHashBlake2b.Should().Be(signed.ContentHashBlake2b,
            Ns + "|canonical-form-not-order-stable");
        resigned.SignatureHex.Should().Be(signed.SignatureHex,
            Ns + "|signature-not-order-stable");
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Receipt_Verify_False()
        => MotifAssetManifestReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Signature_Fails_Verify()
    {
        var draft = Draft();
        MotifAssetManifestReceiptSigner.Verify(draft, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Is_Deterministic()
    {
        var a = MotifAssetManifestReceiptSigner.CanonicalJson(Draft());
        var b = MotifAssetManifestReceiptSigner.CanonicalJson(Draft());
        a.Should().Equal(b);
    }

    [Fact(DisplayName = Ns + " | sign throws on null receipt")]
    public void Sign_Null_Throws()
    {
        Action act = () => MotifAssetManifestReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | tampered OperatorId fails verify")]
    public void Tampered_OperatorId_Fails_Verify()
    {
        var signed   = MotifAssetManifestReceiptSigner.Sign(Draft(), D, E, N);
        var tampered = signed with { OperatorId = "rogue" };
        MotifAssetManifestReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
